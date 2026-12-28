using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using ApiEmmet.VisualStudio.Backend;
using Newtonsoft.Json.Linq;
using Microsoft.VisualStudio.Shell;

namespace ApiEmmet.VisualStudio;

internal sealed partial class Workspace
{
    private bool previewing;

    private void Expansion() => Loaded+=(_,_)=> { ThreadHelper.ThrowIfNotOnUIThread(); Generate(null); };

    private void ResetPanel()
    {
        panel.Children.Clear();
        actions.Children.Clear();
        status.Text="";
        details.Clear();
        Add(panel,status,Dock.Bottom);
        Add(panel,actions,Dock.Bottom);
        Button("Close",Close,true);
    }

    private void Generate(JObject? row)
    {
        ResetPanel();
        var id=row?["identity"];
        bool dependencies=command==17;
        string subject=row==null ? target!.Text : id==null ?
            $"api:{row["alias"]}:dto:{Uri.EscapeDataString((string)row["name"]!)}:model" :
            $"api:{id["alias"]}:{id["method"]}:{id["path"]}";
        bool fixedEntry=dependencies || id==null && subject.Count(x=>x==':')>=3;
        Field("Target",new TextBox { IsReadOnly=true, Text=subject });
        Field("Profile for this request",profiles);
        if (!fixedEntry) Field("Template",templates);
        var json=new CheckBox { Content="Use application/json for request and success bodies" };
        if (!dependencies && (row==null || id!=null)) Field("Media override",json);
        var combined=new CheckBox { Content="Include DTOs" };
        if (id!=null && !dependencies && catalog.Supports("dtoGeneration")) Field("Companions",combined);
        templates.SelectionChanged+=(_,_)=>
        {
            combined.IsEnabled=(string?)templates.SelectedItem=="csharp-service";
            if (!combined.IsEnabled) combined.IsChecked=false;
        };
        profiles.SelectionChanged+=(_,_)=>
        {
            if (profiles.SelectedIndex>=0) Run(EntriesAsync);
        };
        Button("Preview",()=>
        {
            if (work!=null || profiles.SelectedIndex<0 || (!fixedEntry && templates.SelectedIndex<0))
            {
                status.Text="Select a generation profile and wait for templates.";
                return;
            }
            Run(async token=>
            {
                var entry=(string?)templates.SelectedItem;
                var text=id==null ? subject : subject+":"+(dependencies?"csharp-service":entry)+
                    (combined.IsChecked==true?":with-dtos":"");
                var result=await catalog.GenerateAsync(text,Profile,fixedEntry || id!=null ? null : entry,
                    dependencies,version,token,json.IsChecked==true);
                token.ThrowIfCancellationRequested();
                catalog.Check(version);
                await jobs.SwitchToMainThreadAsync(token);
                ShowPreview(result);
            },true);
        });
        panel.Children.Add(details);
        Run(ChoicesAsync);
    }

    private void ShowPreview(Preview result)
    {
        previewing=true;
        ResetPanel();
        Title="API Emmet · Preview";
        var files=new ComboBox { ItemsSource=result.Files.Select(x=>x.Name).ToArray() };
        Field("Source",files);
        var metadata=new TextBox { IsReadOnly=true,Height=155,Text=result.Metadata,
            VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto };
        Field("Generation details",metadata);
        files.SelectionChanged+=(_,_)=>
        {
            if (files.SelectedIndex>=0) details.Text=result.Files[files.SelectedIndex].Code;
        };
        panel.Children.Add(details);
        files.SelectedIndex=0;
        Button("Copy source",()=>
        {
            catalog.Check(version);
            Clipboard.SetText(result.Files[files.SelectedIndex].Code);
            status.Text="Copied selected source. "+status.Text;
        }).IsEnabled=result.Files.Count!=0;
        bool safe=result.Insertable && target?.Valid()==true;
        Button("Insert",()=>
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            if (target?.Valid()!=true) { status.Text="Editor changed. Preview again."; return; }
            Insertion=result.Files[0].Code;
            Close();
        }).IsEnabled=safe;
        status.Text=result.Incomplete ? "Incomplete output. Review diagnostics before copying." :
            result.Files.Count>1 ? "Companion files required. Copy each individually. Insertion disabled." :
            result.Files.Count==0 ? "No source returned. Check dependencies and diagnostics." :
            safe ? "Review dependencies and referenced types before inserting. No files will be saved." :
            "Copy only. No safe insertion point in the original editor.";
    }
}
