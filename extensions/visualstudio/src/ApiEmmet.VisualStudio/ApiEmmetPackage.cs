using System;
using System.ComponentModel.Design;
using System.Runtime.InteropServices;
using System.Threading;
using ApiEmmet.VisualStudio.Backend;
using Microsoft.VisualStudio;
using Microsoft.VisualStudio.ComponentModelHost;
using Microsoft.VisualStudio.TextManager.Interop;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.Interop;
using Task = System.Threading.Tasks.Task;

namespace ApiEmmet.VisualStudio;

[PackageRegistration(UseManagedResourcesOnly = true, AllowsBackgroundLoading = true)]
[ProvideOptionPage(typeof(CompletionOptions),"API Emmet","Completion",0,0,true)]
[ProvideMenuResource("Menus.ctmenu", 1)]
[Guid("2BBC0FAD-3852-45BA-A71F-866D20C17615")]
public sealed class ApiEmmetPackage : AsyncPackage, IVsSolutionEvents
{
    private static readonly Guid Group = new("E3B8F1F3-8C48-4660-B13B-DAFF43053517");
    private readonly Session session = new();
    private IVsSolution? solution;
    private IVsOutputWindowPane? pane;
    private uint cookie;
    private int lines;
    private bool busy;
    private CompletionAccess? completion;
    private Editors editors=null!;
    private IVsMonitorSelection monitor=null!;

    protected override async Task InitializeAsync(CancellationToken token, IProgress<ServiceProgressData> progress)
    {
        await JoinableTaskFactory.SwitchToMainThreadAsync(token);
        if (await GetServiceAsync(typeof(SVsTextManager)) is not IVsTextManager manager ||
            await GetServiceAsync(typeof(SComponentModel)) is not IComponentModel model ||
            await GetServiceAsync(typeof(SVsShellMonitorSelection)) is not IVsMonitorSelection selection ||
            await GetServiceAsync(typeof(SVsSolution)) is not IVsSolution host ||
            await GetServiceAsync(typeof(SVsOutputWindow)) is not IVsOutputWindow output ||
            await GetServiceAsync(typeof(IMenuCommandService)) is not OleMenuCommandService menu)
            throw new InvalidOperationException("Missing Visual Studio shell service.");

        token.ThrowIfCancellationRequested();
        editors=new Editors(manager,model);
        monitor=selection;
        var id = Group;
        ErrorHandler.ThrowOnFailure(output.CreatePane(ref id, "API Emmet", 1, 1));
        ErrorHandler.ThrowOnFailure(output.GetPane(ref id, out pane));
        solution = host;
        ErrorHandler.ThrowOnFailure(host.AdviseSolutionEvents(this, out cookie));
        session.Changed += Report;
        SyncContext();
        completion=model.GetService<CompletionAccess>();
        completion.Attach(session,(CompletionOptions)GetDialogPage(typeof(CompletionOptions)));
        for (int i = 0; i < 21; i++)
        {
            int command = i;
            var item = new OleMenuCommand((s, e) => JoinableTaskFactory.RunAsync(() => ExecuteAsync(command))
                .FileAndForget("ApiEmmet/Command"), new CommandID(Group, 0x100 + command));
            item.BeforeQueryStatus += (s, e) =>
            {
                ThreadHelper.ThrowIfNotOnUIThread();
                if (command==14) item.Visible=editors.Active()!=null;
                item.Enabled = command switch
                {
                    0 => session.HasSolution && session.State == SessionState.Disabled,
                    2 => session.CanRestart,
                    1 or 3 => true,
                    _ => (command is not (14 or 15) || editors.Active()!=null) && !busy && session.Current is Catalog c && (command == 4 || c.Count > 0 || command is 12 or 13 or >=18) &&
                        (command < 12 || c.CanGenerate) && (command is not (10 or 11 or 16 or 17) || c.Supports("dtoGeneration"))
                };
            };
            menu.AddCommand(item);
        }
        Write("Initialized");
    }

    private string? CurrentSolution()
    {
        ThreadHelper.ThrowIfNotOnUIThread();
        if (solution == null || ErrorHandler.Failed(solution.GetSolutionInfo(out _, out var file, out _)) ||
            string.IsNullOrWhiteSpace(file) || !System.IO.Path.IsPathRooted(file)) return null;
        return file;
    }

    private void SyncContext()
    {
        ThreadHelper.ThrowIfNotOnUIThread();
        session.SetContext(CurrentSolution());
    }

    private async Task ExecuteAsync(int command)
    {
        await JoinableTaskFactory.SwitchToMainThreadAsync(DisposalToken);
        SyncContext();
        if (command == 1 || command == 3)
        {
            if (command == 1) Write("Status " + session.Status);
            pane?.Activate();
            if (await GetServiceAsync(typeof(SVsUIShell)) is IVsUIShell shell)
            {
                var window = VSConstants.StandardToolWindows.Output;
                if (ErrorHandler.Succeeded(shell.FindToolWindow(0, ref window, out var frame))) frame?.Show();
            }
            return;
        }
        try
        {
            if (command >= 4 && !busy && session.Current is Catalog catalog)
            {
                busy=true;
                try
                {
                    if (command==19 && !catalog.Supports("remoteLoading"))
                    {
                        if (VsShellUtilities.ShowMessageBox(this,
                            "Restart the private backend with HTTPS support? This clears loaded APIs, template grants and settings. Each URL requires separate approval.",
                            "API Emmet",OLEMSGICON.OLEMSGICON_QUERY,OLEMSGBUTTON.OLEMSGBUTTON_YESNO,OLEMSGDEFBUTTON.OLEMSGDEFBUTTON_SECOND)
                            !=(int)VSConstants.MessageBoxResult.IDYES) return;
                        await session.EnableHttpsAsync(catalog,true);
                        await JoinableTaskFactory.SwitchToMainThreadAsync(DisposalToken);
                        catalog=session.Current ?? throw new OperationCanceledException();
                    }
                    using var target=command>=8 && command<18 && command is not (12 or 13)
                        ? editors.Capture(command is 14 or 15,catalog) : null;
                    if (command is 14 or 15 && target==null)
                    {
                        VsShellUtilities.ShowMessageBox(this,"Select one api: abbreviation in a direct C# view or place the caret inside it.",
                            "API Emmet",OLEMSGICON.OLEMSGICON_INFO,OLEMSGBUTTON.OLEMSGBUTTON_OK,OLEMSGDEFBUTTON.OLEMSGDEFBUTTON_FIRST);
                        return;
                    }
                    target?.Watch(monitor);
                    var shell=await GetServiceAsync(typeof(EnvDTE.DTE)) as EnvDTE.DTE;
                    await JoinableTaskFactory.SwitchToMainThreadAsync(DisposalToken);
                    if (session.Current!=catalog) return;
                    var window=new Workspace(JoinableTaskFactory,catalog,command,target,
                        new ProjectReader(solution!,editors,JoinableTaskFactory,shell));
                    window.Open();
                    if (window.Insertion is string code)
                    {
                        using var pin=await catalog.PinPackAsync(catalog.Revision,catalog.Lifetime);
                        if (!await window.CurrentProjectAsync() || session.Current!=catalog || target?.Insert(code)!=true)
                            VsShellUtilities.ShowMessageBox(this,"Editor context changed or read-only. No insertion. Preview again to copy.",
                                "API Emmet",OLEMSGICON.OLEMSGICON_INFO,OLEMSGBUTTON.OLEMSGBUTTON_OK,OLEMSGDEFBUTTON.OLEMSGDEFBUTTON_FIRST);
                    }
                }
                finally { busy=false; }
                return;
            }
            if (command == 0)
            {
                var epoch = session.Epoch;
                var file = CurrentSolution();
                if (file == null || !session.HasSolution || session.State != SessionState.Disabled) return;
                var answer = VsShellUtilities.ShowMessageBox(this,
                    "Allow the installed local API Emmet backend for this solution until it closes?\n\n" + file +
                    "\n\nNo specification, remote, custom template or output file access is granted.",
                    "API Emmet", OLEMSGICON.OLEMSGICON_QUERY, OLEMSGBUTTON.OLEMSGBUTTON_YESNO,
                    OLEMSGDEFBUTTON.OLEMSGDEFBUTTON_SECOND);
                SyncContext();
                if (answer != (int)VSConstants.MessageBoxResult.IDYES || !session.Authorize(file, epoch))
                {
                    Write("Activation denied");
                    return;
                }
                await session.StartAsync();
            }
            else if (command == 2 && session.CanRestart) await session.RestartAsync();
        }
        catch (OperationCanceledException) { }
        catch (Exception) { Write("Operation failed. Check package installation and backend status."); }
    }

    private void Report(SessionEvent message)
    {
        JoinableTaskFactory.RunAsync(async () =>
        {
            await JoinableTaskFactory.SwitchToMainThreadAsync();
            if (!DisposalToken.IsCancellationRequested) Write(message.ToString());
        }).FileAndForget("ApiEmmet/Output");
    }

    private void Write(string message)
    {
        ThreadHelper.ThrowIfNotOnUIThread();
        if (++lines > 200) { pane?.Clear(); lines = 1; }
        if (pane != null && ErrorHandler.Succeeded(pane.OutputString("[API Emmet] " + message + "\n")))
            ActivityLog.LogInformation("API Emmet", message);
    }

    protected override void Dispose(bool disposing)
    {
        ThreadHelper.ThrowIfNotOnUIThread();
        if (disposing)
        {
            completion?.Detach();
            session.Changed -= Report;
            session.Dispose();
            if (cookie != 0) solution?.UnadviseSolutionEvents(cookie);
            cookie = 0;
        }
        base.Dispose(disposing);
    }

    public int OnAfterOpenSolution(object reserved, int created) { ThreadHelper.ThrowIfNotOnUIThread(); SyncContext(); return VSConstants.S_OK; }
    public int OnBeforeCloseSolution(object reserved) { session.SetContext(null); return VSConstants.S_OK; }
    public int OnAfterCloseSolution(object reserved) { session.SetContext(null); return VSConstants.S_OK; }
    public int OnAfterOpenProject(IVsHierarchy project, int added) => VSConstants.S_OK;
    public int OnQueryCloseProject(IVsHierarchy project, int removing, ref int cancel) => VSConstants.S_OK;
    public int OnBeforeCloseProject(IVsHierarchy project, int removed) => VSConstants.S_OK;
    public int OnAfterLoadProject(IVsHierarchy stub, IVsHierarchy real) => VSConstants.S_OK;
    public int OnQueryUnloadProject(IVsHierarchy real, ref int cancel) => VSConstants.S_OK;
    public int OnBeforeUnloadProject(IVsHierarchy real, IVsHierarchy stub) => VSConstants.S_OK;
    public int OnQueryCloseSolution(object reserved, ref int cancel) => VSConstants.S_OK;
}
