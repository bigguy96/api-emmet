using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace ApiEmmet.VisualStudio.Backend;

internal enum SessionState { Disabled, Authorized, Starting, Ready, Faulted, Stopping, Disposed }
internal enum SessionEvent { Authorized, Starting, Ready, Restarting, Revoked, Stopped, ForcedStop, Timeout, Incompatible, Failed, Disconnected }
internal enum Permission { StartBackend, LocalSpecification, RemoteSpecification, CustomPacks, FileWrite }

internal sealed partial class Session : IDisposable
{
    private readonly object gate = new();
    private string? identity;
    private long epoch;
    private SessionState state;
    private OwnedProcess? owner;
    private Catalog? catalog;
    internal Catalog? Current { get { lock (gate) return catalog; } }
    internal void Revoke()
    {
        lock (gate)
        {
            if (state == SessionState.Disposed) return;
            Invalidate();
            state = SessionState.Disabled;
            Changed?.Invoke(SessionEvent.Revoked);
        }
    }
    private CancellationTokenSource lifetime = new();
    private Task transition = Task.CompletedTask;
    internal event Action<SessionEvent>? Changed;
    internal SessionState State { get { lock (gate) return state; } }
    internal bool HasSolution { get { lock (gate) return identity != null; } }
    internal long Epoch { get { lock (gate) return epoch; } }
    internal bool CanRestart { get { lock (gate) return state is SessionState.Ready or SessionState.Faulted; } }
    internal int? ProcessId { get { lock (gate) return owner?.Id; } }
    internal string Status
    {
        get
        {
            lock (gate) return state == SessionState.Ready
                ? "Ready · protocol v1 · "+(catalog!.Supports("remoteLoading")?"HTTPS by approval":"local only")+" · PID " + owner!.Id : state.ToString();
        }
    }

    internal bool Allows(Permission permission)
    {
        lock (gate) return permission == Permission.StartBackend && identity != null &&
            state is SessionState.Authorized or SessionState.Starting or SessionState.Ready or SessionState.Faulted;
    }

    internal void SetContext(string? file)
    {
        lock (gate)
        {
            if (state == SessionState.Disposed || identity == file) return;
            Invalidate();
            identity = file;
            state = SessionState.Disabled;
            Changed?.Invoke(SessionEvent.Revoked);
        }
    }

    internal bool Authorize(string file, long expectedEpoch)
    {
        lock (gate)
        {
            if (state != SessionState.Disabled || epoch != expectedEpoch || file != identity ||
                string.IsNullOrWhiteSpace(file)) return false;
            state = SessionState.Authorized;
            Changed?.Invoke(SessionEvent.Authorized);
            return true;
        }
    }

    internal Task StartAsync() => LaunchAsync(false);

    private Task LaunchAsync(bool remote)
    {
        lock (gate)
        {
            if (!Allows(Permission.StartBackend)) throw new UnauthorizedAccessException();
            if (state == SessionState.Starting) return transition;
            if (state == SessionState.Ready) return Task.CompletedTask;
            if (state != SessionState.Authorized) throw new InvalidOperationException();
            state = SessionState.Starting;
            var generation = epoch;
            var token = lifetime.Token;
            Changed?.Invoke(SessionEvent.Starting);
            // Queue native launch, inventory hashing and handshake behind any detached
            // owner's shutdown. These operations must never run on the shell scheduler.
            transition = transition.ContinueWith(previous =>
            {
                _ = previous.Exception;
                token.ThrowIfCancellationRequested();
                return ConnectAsync(generation,token,remote);
            }, CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default).Unwrap();
            return transition;
        }
    }

    private async Task ConnectAsync(long generation, CancellationToken token,bool remote)
    {
        OwnedProcess? candidate = null;
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromSeconds(10));
        try
        {
            candidate = OwnedProcess.Start(deadline.Token,remote);
            await candidate.Client.InitializeAsync(deadline.Token,remote:remote).ConfigureAwait(false);
            lock (gate)
            {
                deadline.Token.ThrowIfCancellationRequested();
                if (generation != epoch) throw new OperationCanceledException();
                owner = candidate;
                catalog = new Catalog(candidate.Client, generation, token, candidate.Dispose);
                state = SessionState.Ready;
                var active = candidate;
                candidate = null;
                active.Client.Disconnected.Register(() => OnDisconnect(active,generation));
                if (owner != active) throw new EndOfStreamException();
                Changed?.Invoke(SessionEvent.Ready);
            }
        }
        catch (Exception ex)
        {
            candidate?.Dispose();
            lock (gate)
            {
                if (generation == epoch)
                {
                    state = SessionState.Faulted;
                    Changed?.Invoke(ex is TimeoutException or OperationCanceledException ? SessionEvent.Timeout :
                        ex is InvalidDataException ? SessionEvent.Incompatible : SessionEvent.Failed);
                }
            }
            throw;
        }
    }

    private void OnDisconnect(OwnedProcess process,long generation)
    {
        lock (gate)
        {
            if (generation != epoch || process != owner) return;
            owner = null;
            catalog = null;
            ++epoch;
            lifetime.Cancel();
            lifetime.Dispose();
            lifetime = new CancellationTokenSource();
            state = SessionState.Faulted;
            Changed?.Invoke(SessionEvent.Disconnected);
        }
        process.Dispose();
    }

    internal Task EnableHttpsAsync(Catalog expected,bool confirmed)
    {
        lock(gate)
        {
            if (!confirmed || catalog!=expected || state!=SessionState.Ready) throw new UnauthorizedAccessException();
            Invalidate();
            state=SessionState.Authorized;
            return LaunchAsync(true);
        }
    }

    internal Task RestartAsync()
    {
        lock (gate)
        {
            if (!CanRestart) throw new UnauthorizedAccessException();
            Changed?.Invoke(SessionEvent.Restarting);
            Invalidate();
            state = SessionState.Authorized;
            return StartAsync();
        }
    }

    // Gate held. Queued shutdown belongs only to the detached owner. New startup
    // awaits that task even if the next solution opens before cleanup finishes.
    private void Invalidate()
    {
        ++epoch;
        catalog = null;
        lifetime.Cancel();
        lifetime.Dispose();
        lifetime = new CancellationTokenSource();
        var old = owner;
        owner = null;
        if (old == null) return;
        state = SessionState.Stopping;
        transition = Task.Run(async () =>
        {
            var graceful = await old.StopAsync().ConfigureAwait(false);
            Changed?.Invoke(graceful ? SessionEvent.Stopped : SessionEvent.ForcedStop);
        });
    }

    // Only a snapshot of the transition, for a bounded headless shutdown check.
    internal async Task WaitForIdleAsync()
    {
        Task observed;
        lock (gate) observed = transition;
        if (await Task.WhenAny(observed, Task.Delay(15000)).ConfigureAwait(false) != observed)
            throw new TimeoutException();
        if (observed.IsFaulted) throw observed.Exception!;
        if (observed.IsCanceled) throw new OperationCanceledException();
    }

    public void Dispose()
    {
        lock (gate)
        {
            if (state == SessionState.Disposed) return;
            Invalidate();
            lifetime.Dispose();
            identity = null;
            state = SessionState.Disposed;
        }
    }
}
