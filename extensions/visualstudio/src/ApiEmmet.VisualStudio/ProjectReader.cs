using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using ApiEmmet.VisualStudio.Backend;
using Microsoft.VisualStudio;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.Interop;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Threading;

namespace ApiEmmet.VisualStudio;

internal sealed class ProjectReader
{
    private readonly IVsSolution solution;
    private readonly Editors editors;
    private readonly JoinableTaskFactory jobs;
    private readonly EnvDTE.DTE? shell;

    internal ProjectReader(IVsSolution solution,Editors editors,JoinableTaskFactory jobs,EnvDTE.DTE? shell)
    {
        this.solution=solution;
        this.editors=editors;
        this.jobs=jobs;
        this.shell=shell;
    }

    // A modal dialog can leave GetActiveView pointing at the last focused
    // buffer even after the IDE has activated another document.
    internal async Task<ProjectContext> ReadForOutputAsync(CancellationToken token)
    {
        var context=await ReadAsync(token);
        await jobs.SwitchToMainThreadAsync(alwaysYield:true,cancellationToken:token);
        if (shell==null || !context.IsCurrent(shell.ActiveDocument?.FullName,editors.Active()))
            throw new ChoiceRequired("Active document changed or is unavailable. Reopen generation.");
        return context;
    }

    // These are UI-affine reads of loaded hierarchies. Never open or evaluate a project.
    internal async Task<ProjectContext> ReadAsync(CancellationToken token)
    {
        await jobs.SwitchToMainThreadAsync(token);
        string path="";
        var owners=new List<string>();
        var names=new List<string>();
        var frameworks=new List<string>();
        var view=editors.Active();
        // A configuration switch can leave both the hierarchy and target framework unchanged.
        var active=shell?.Solution.SolutionBuild.ActiveConfiguration as EnvDTE80.SolutionConfiguration2;
        var configuration=active?.Name ?? "";
        var platform=active?.PlatformName ?? "";
        ProjectContext Unknown() => new(path,string.Join("|",owners),"Unresolved or unsaved","",true,view,
            configuration,platform);
        try
        {
            if (view==null || !editors.Services.GetService<ITextDocumentFactoryService>()
                .TryGetTextDocument(view.TextBuffer,out var doc) || !Path.IsPathRooted(path=doc.FilePath)) return Unknown();
            var type=Guid.Empty;
            ErrorHandler.ThrowOnFailure(solution.GetProjectEnum((uint)__VSENUMPROJFLAGS.EPF_LOADEDINSOLUTION,
                ref type,out var projects));
            var buffer=new IVsHierarchy[1];
            bool uncertain=false;
            for (int i=0;i<=48;i++)
            {
                token.ThrowIfCancellationRequested();
                if (i%4==0) await jobs.SwitchToMainThreadAsync(alwaysYield:true,cancellationToken:token);
                ErrorHandler.ThrowOnFailure(projects.Next(1,buffer,out var fetched));
                if (fetched==0)
                    return owners.Count==0 ? Unknown() : new ProjectContext(path,string.Join("|",owners),
                        string.Join(", ",names),string.Join("; ",frameworks),uncertain || owners.Count!=1,view,
                        configuration,platform);
                var hierarchy=buffer[0];
                if (hierarchy is not IVsProject project) continue;
                ErrorHandler.ThrowOnFailure(project.IsDocumentInProject(path,out int found,new VSDOCUMENTPRIORITY[1],out uint item));
                if (found==0) continue;
                ErrorHandler.ThrowOnFailure(solution.GetGuidOfProject(hierarchy,out var id));
                // Classic C# can return an empty canonical root name. Ask the
                // project for its root moniker before falling back to CPS.
                if (ErrorHandler.Failed(project.GetMkDocument(VSConstants.VSITEMID_ROOT,out var file)) ||
                    string.IsNullOrEmpty(file) || !file.EndsWith(".csproj",StringComparison.OrdinalIgnoreCase))
                    hierarchy.GetCanonicalName(VSConstants.VSITEMID_ROOT,out file);
                if (string.IsNullOrEmpty(file) || !Path.IsPathRooted(file))
                {
                    ErrorHandler.ThrowOnFailure(solution.GetUniqueNameOfProject(hierarchy,out var unique));
                    ErrorHandler.ThrowOnFailure(solution.GetSolutionInfo(out var directory,out _,out _));
                    file=Path.GetFullPath(Path.Combine(directory,unique));
                }
                owners.Add(id+"|"+file+"|"+item);
                names.Add(Path.GetFileNameWithoutExtension(file));
                if (hierarchy is not IVsBuildPropertyStorage storage) return Unknown();
                string Property(string key)
                {
                    ThreadHelper.ThrowIfNotOnUIThread();
                    return ErrorHandler.Succeeded(storage.GetPropertyValue(key,null,
                        (uint)_PersistStorageType.PST_PROJECT_FILE,out var value)) ? value ?? "" : "";
                }
                var tfm=Property("TargetFrameworks");
                if (tfm.Length==0) tfm=Property("TargetFramework");
                if (tfm.Length==0 && Property("TargetFrameworkIdentifier") is "" or ".NETFramework")
                    tfm=Property("TargetFrameworkVersion");
                frameworks.Add(tfm);
                storage.GetItemAttribute(item,"Link",out var link);
                uncertain|=!string.IsNullOrEmpty(link) || !file.EndsWith(".csproj",StringComparison.OrdinalIgnoreCase)
                    || !path.StartsWith(Path.GetDirectoryName(file)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException) { return Unknown(); }
        return Unknown();
    }
}
