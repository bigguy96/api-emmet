using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using ApiEmmet.VisualStudio.Backend;
using Newtonsoft.Json.Linq;

namespace ApiEmmet.VisualStudio;

internal sealed partial class Workspace
{
    private bool writing;

    private void OutputActions(IReadOnlyList<(string Name,string Code)> files,TextBox metadata,bool scaffold)
    {
        string summary=metadata.Text;
        var destination=new TextBox { MaxLength=230,ToolTip="Existing absolute local folder. No files will be replaced." };
        Field("Existing output folder",destination);
        OutputPlan? plan=null;
        var review=Button("Review folder",()=>Run(async token=>
        {
            var result=await OutputPlan.PrepareAsync(catalog,version,project!,destination.Text,files,scaffold,token);
            token.ThrowIfCancellationRequested();
            catalog.Check(version);
            metadata.Text=result.Review+"\r\n"+summary;
            metadata.ScrollToHome();
            plan=result.Conflict ? null : result;
            status.Text=result.Conflict ? "Conflicts found. Choose another folder." :
                "Review every proposed path and file before authorizing. Files are created individually. No rollback.";
        },true));
        var create=Button("Authorize and create",()=>
        {
            var approved=plan;
            if (approved==null || work!=null) throw new ChoiceRequired("Review a conflict-free output folder first.");
            plan=null;
            Run(async token=>
            {
                writing=true;
                try
                {
                    status.Text="Creating reviewed files. Close to request cancellation after the current file.";
                    var report=await approved.ExecuteAsync(true,reader.ReadForOutputAsync,token);
                    metadata.Text=report;
                    metadata.ScrollToHome();
                    status.Text=scaffold ? "Check results. Use Manage Template Packs separately to authorize a complete pack." :
                        "Check results and Build Action in Solution Explorer. For excluded files use Add > Existing Item and select Compile.";
                }
                finally { writing=false; }
            },true);
        });
        destination.TextChanged+=(_,_)=> { plan=null; metadata.Text=summary; };
        review.ToolTip="Check all files, conflicts and the folder identity.";
        create.ToolTip="Only the files in the reviewed plan will be created.";
    }

    private void Scaffold()
    {
        Title="API Emmet · Scaffold template pack";
        var id=new TextBox { MaxLength=64 };
        var display=new TextBox { MaxLength=100 };
        var mode=new ComboBox { ItemsSource=new[]{"Complete pack","service","inline","dto"},SelectedIndex=0 };
        Field("Pack ID",id);
        Field("Display name",display);
        Field("Profile",profiles);
        Field("Template modes",mode);
        Button("Preview scaffold",()=>Run(async token=>
        {
            if (profiles.SelectedIndex<0 || string.IsNullOrWhiteSpace(display.Text))
                throw new ChoiceRequired("Choose a profile and enter the pack ID and display name.");
            var request=new JObject { ["id"]=id.Text,["displayName"]=display.Text,["profile"]=Profile["id"] };
            if (mode.SelectedIndex>0) request["mode"]=(string)mode.SelectedItem;
            var response=(JObject)await catalog.ReadAsync("template/scaffold",request,version,token);
            token.ThrowIfCancellationRequested();
            var entries=response.Properties().Select(p=>(Name:p.Name,Code:p.Value.ToString())).ToArray();
            ResetPanel();
            var list=new ComboBox { ItemsSource=entries.Select(e=>e.Name).ToArray() };
            Field("Starter files ("+entries.Length+")",list);
            System.Windows.Automation.AutomationProperties.SetName(details,"Starter file contents");
            list.SelectionChanged+=(_,_)=> { if (list.SelectedIndex>=0) details.Text=entries[list.SelectedIndex].Code; };
            list.SelectedIndex=0;
            var info=new TextBox { IsReadOnly=true,Height=160,Text=Display.Details(request),
                VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto };
            Field("Output plan",info);
            OutputActions(entries,info,true);
            panel.Children.Add(details);
            status.Text="Choose an empty existing folder. The full source tree is required for validation. Loading is separate.";
        },true));
        Loaded+=(_,_)=>Run(ChoicesAsync);
    }
}
