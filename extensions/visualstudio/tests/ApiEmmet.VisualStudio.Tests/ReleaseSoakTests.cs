using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ApiEmmet.VisualStudio.Backend;
using Xunit;

namespace ApiEmmet.VisualStudio.Backend
{
    internal sealed partial class Catalog
    {
        internal int PendingForTest => rpc.Pending;
    }
}

namespace ApiEmmet.VisualStudio.Tests
{
    [Collection("Reviewed output")]
    public sealed class ReleaseSoakTests
    {
        [Fact]
        public Task BoundedCycles() => RunAsync(false);

        [Fact]
        public Task SustainedSession() => RunAsync(true);

        private static async Task RunAsync(bool reuse)
        {
            var seconds = int.Parse(Environment.GetEnvironmentVariable(reuse ? "API_EMMET_SESSION_SECONDS" : "API_EMMET_SOAK_SECONDS") ?? "0", CultureInfo.InvariantCulture);
            Assert.InRange(seconds, 0, 1800);
            var clock = Stopwatch.StartNew();
            using var host = Process.GetCurrentProcess();
            using var log = new StreamWriter(Path.Combine(AppContext.BaseDirectory, $"{(reuse ? "session" : "soak")}-{seconds}.csv")) { AutoFlush = true };
            log.WriteLine("cycle,elapsedMs,metric,value");
            int cycle = 0;
            void Record(string metric, double value) => log.WriteLine(FormattableString.Invariant($"{cycle},{clock.ElapsedMilliseconds},{metric},{value:F3}"));
            async Task Time(string metric, Func<Task> action)
            {
                var timer = Stopwatch.StartNew();
                await action();
                Record(metric, timer.Elapsed.TotalMilliseconds);
            }
            do
            {
                if (!reuse) cycle++;
                using var session = new Session();
                await Time("startup", () => CatalogTests.Start(session));
                using var child = Process.GetProcessById(session.ProcessId!.Value);
                var c = session.Current!;
                var root = await PackTests.StarterAsync(c);
                try
                {
                    var profile = (await c.ProfilesAsync(c.Revision, default)).Single(p => (string)p["id"]! == "csharp-net10");

                    void Sample(Process process, string label)
                    {
                        process.Refresh();
                        Record(label+"WS",process.WorkingSet64);
                        Record(label+"Private",process.PrivateMemorySize64);
                        Record(label+"Handles",process.HandleCount);
                        Record(label+"Threads",process.Threads.Count);
                        Record(label+"CpuMs",process.TotalProcessorTime.TotalMilliseconds);
                    }
                    do
                    {
                        if (reuse) cycle++;
                        await Time("load", () => c.LoadAsync("dispatch", CatalogTests.Fixture(), true, default));
                        await Time("second", () => c.LoadAsync("smart", Path.Combine(AppContext.BaseDirectory,"Fixtures","Smart.yaml"), true, default));
                        if (!reuse || cycle == 1) await Time("pack", async () => await c.SetPackAsync(await c.ValidatePackAsync(root,true,c.Revision,default),c.Revision,default));
                        var prefix = CompletionTests.Parse("api:dispatch:get:");
                        for (int i = 0; i < 4; i++)
                        {
                            await Time("endpoint", async () => Assert.NotEmpty((await c.PageAsync(false,"dispatch","dispatch","",0,c.Revision,default)).Rows));
                            await Time("schema", async () => Assert.NotEmpty((await c.PageAsync(true,"dispatch","Cargo","",0,c.Revision,default)).Rows));
                            await Time("typing", async () =>
                            {
                                for (int j = 0; j < 8; j++)
                                {
                                    using var cancel = new CancellationTokenSource();
                                    var request = c.SuggestAsync(prefix,c.Revision,cancel.Token);
                                    cancel.Cancel();
                                    try { await request; }
                                    catch (OperationCanceledException) when (cancel.IsCancellationRequested) { }
                                }
                                Assert.NotEmpty(await c.SuggestAsync(prefix,c.Revision,default));
                            });
                            await Time("combined", async () => Assert.NotEmpty((await c.GenerateAsync(
                                "api:dispatch:get:fetch_dispatch:csharp-service:with-dtos",profile,null,false,c.Revision,default)).Files));
                            await Time("dto", async () => Assert.NotEmpty((await c.BatchAsync("dispatch",null,profile,c.Revision,default)).Files));
                            await Time("reload", () => c.ReloadAsync("dispatch",default));
                        }
                        Record("loaded",c.Count);
                        Sample(child,"loaded");
                        await c.UnloadAsync("smart",default);
                        await c.UnloadAsync("dispatch",default);
                        Assert.Equal(0,c.Count);
                        Record("pending", c.PendingForTest);
                        Assert.Equal(0,c.PendingForTest);
                        Record("unloaded",c.Count);
                        Sample(child,"child");
                        Sample(host,"runner");
                        Record("runnerHeap",GC.GetTotalMemory(false));
                        Record("gen2",GC.CollectionCount(2));
                        Assert.Equal(child.Id,session.ProcessId);
                        if (reuse && seconds > 0) await Task.Delay(500);
                    } while (reuse && clock.Elapsed.TotalSeconds < seconds);
                    session.Revoke();
                    await session.WaitForIdleAsync();
                    Assert.True(child.WaitForExit(5000));
                    host.Refresh();
                    Record("hostWS",host.WorkingSet64);
                    Record("hostHandles",host.HandleCount);
                    Record("hostCpuMs",host.TotalProcessorTime.TotalMilliseconds);
                    Record("hostHeap",GC.GetTotalMemory(false));
                }
                finally { Directory.Delete(root,true); }
                if (!reuse && seconds > 0) await Task.Delay(500);
            } while (!reuse && clock.Elapsed.TotalSeconds < seconds);
        }
    }
}
