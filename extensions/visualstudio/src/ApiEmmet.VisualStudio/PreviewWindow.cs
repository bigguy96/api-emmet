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

    private static TextBlock Note(StackPanel host,string text)
    {
        var note=new TextBlock { Text=text, TextWrapping=TextWrapping.Wrap,Margin=new Thickness(4) };
        host.Children.Add(note);
        return note;
    }

    private static void Input(StackPanel host,string label,Control control)
    {
        var row=new DockPanel { Margin=new Thickness(4) };
        row.Children.Add(new Label { Content=label,Target=control,Width=190 });
        System.Windows.Automation.AutomationProperties.SetName(control,label);
        row.Children.Add(control);
        host.Children.Add(row);
    }

    private static ComboBox Pick(StackPanel host,string label,string[] items,string? initial,Action<string> changed)
    {
        var combo=new ComboBox { ItemsSource=items,SelectedItem=initial };
        combo.SelectionChanged+=(_,_)=> { if (combo.SelectedItem is string value) changed(value); };
        Input(host,label,combo);
        return combo;
    }

    private static void Toggle(StackPanel host,string label,bool initial,Action<bool> changed)
    {
        var box=new CheckBox { Content=label,IsChecked=initial,Margin=new Thickness(5) };
        box.Checked+=(_,_)=>changed(true);
        box.Unchecked+=(_,_)=>changed(false);
        host.Children.Add(box);
    }

    private static void Options(StackPanel host,GenerationForm form)
    {
        var id=form.Inspection["endpoint"]!["identity"]!;
        Note(host,string.Join("  ",new[]{"alias","method","operationId","path"}.Select(k=>GenerationForm.Plain(id[k]))));
        if (form.Protected)
        {
            Note(host,"Authentication uses application-supplied credentials. Provider mode requires HTTPS and disables redirects.");
            foreach(var item in form.Alternatives)
                Note(host,GenerationForm.Requirement(item)+(GenerationForm.Available(item)?"":" - provider unsupported. Supply authentication externally."));
            Pick(host,"Authentication",form.Strategies,form.Strategy,v=>form.Strategy=v);
            if (form.Alternatives.Length>1)
            {
                var available=form.Alternatives.Where(GenerationForm.Available).ToArray();
                Pick(host,"Alternative (OR)",available.Select(GenerationForm.Requirement).ToArray(),null,
                    value=>form.Alternative=(int)available.Single(a=>GenerationForm.Requirement(a)==value)["index"]!);
            }
        }
        else Note(host,"Anonymous");
        foreach(var header in form.Headers) Note(host,form.Header(header));
        if (form.Headers.Any(h=>!(bool)h["required"]!))
            Toggle(host,"Include optional headers as a group",form.IncludeOptional,v=>form.IncludeOptional=v);
        var transfer=new StackPanel();
        void Streams()
        {
            transfer.Children.Clear();
            if (form.Request!=null)
                foreach(var part in form.Requests[form.Request]["fields"]!.Take(64))
                    Note(transfer,GenerationForm.Plain(part["name"])+" - "+GenerationForm.Plain(part["kind"])+
                        ((bool)part["multiple"]!?" list":"")+((bool)part["required"]!?" required":" optional"));
            if (form.Upload)
            {
                Note(transfer,"Preserve keeps caller streams open. Transfer lets generated code dispose them.");
                Pick(transfer,"Upload ownership",form.Inspection["streamOwnerships"]!.Values<string>().Cast<string>().ToArray(),
                    form.Ownership,v=>form.Ownership=v);
            }
            if (form.Streaming)
            {
                Note(transfer,"Supply a destination stream or dispose the returned owned download.");
                Pick(transfer,"Download strategy",form.Inspection["downloadStrategies"]!.Values<string>().Cast<string>().ToArray(),
                    form.Download,v=>form.Download=v);
                Toggle(transfer,"Include download metadata",form.Metadata,v=>form.Metadata=v);
            }
        }
        if (form.Requests.Count>0) Pick(host,"Request media",form.Requests.Keys.ToArray(),form.Request,v=> { form.Request=v; Streams(); });
        if (form.Responses.Count>0) Pick(host,"Response media",form.Responses.Keys.ToArray(),form.Response,v=> { form.Response=v; Streams(); });
        host.Children.Add(transfer);
        Streams();
    }

    private void Generate(JObject? row)
    {
        var id=row?["identity"];
        bool dependencies=command==17;
        bool batch=(bool?)row?["batch"]==true;
        var keys=(row?["schemas"] as JArray)?.Values<string>().Cast<string>().ToArray();
        string subject=batch ? row!["alias"]+" / "+(keys==null?"All schemas":string.Join(", ",keys)) :
            row==null ? target!.Text : id==null ?
            $"api:{row["alias"]}:dto:{Uri.EscapeDataString((string)row["name"]!)}:model" :
            $"api:{id["alias"]}:{id["method"]}:{id["path"]}";
        bool fixedEntry=batch || dependencies || id==null && subject.Count(x=>x==':')>=3;
        var body=new StackPanel();
        var scroll=new ScrollViewer { Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto };
        Note(body,GenerationForm.Plain(subject));
        var context=Note(body,"Checking project…");
        Input(body,"Profile for this request",profiles);
        var compatibility=Note(body,"");
        if (!fixedEntry) Input(body,"Template",templates);
        var combined=new CheckBox { Content="Include DTOs",Margin=new Thickness(5) };
        if (id!=null && !dependencies && catalog.Supports("dtoGeneration")) body.Children.Add(combined);
        templates.SelectionChanged+=(_,_)=>
        {
            combined.IsEnabled=(string?)templates.SelectedItem=="csharp-service";
            if (!combined.IsEnabled) combined.IsChecked=false;
        };
        var fields=new StackPanel();
        body.Children.Add(fields);
        GenerationForm? form=null;
        bool ready=false;
        string Text() => id==null ? subject : subject+":"+(dependencies?"csharp-service":templates.SelectedItem)+
            (combined.IsChecked==true?":with-dtos":"");
        string? Entry() => fixedEntry || id!=null ? null : (string?)templates.SelectedItem;
        void Configure()
        {
            ResetPanel();
            Title="API Emmet · Configure";
            panel.Children.Add(scroll);
            Button("Preview",()=>
            {
                if (work!=null || !ready || profiles.SelectedIndex<0 || (!fixedEntry && templates.SelectedIndex<0))
                {
                    if (ready || profiles.SelectedIndex<0) status.Text="Choose a profile and wait for configuration.";
                    return;
                }
                Run(async token=>
                {
                    body.IsEnabled=false;
                    try
                    {
                        var summary=context.Text+"\r\n"+compatibility.Text+"\r\n"+
                            (form?.Summary() ?? "DTO");
                        var result=batch ? await catalog.BatchAsync((string)row!["alias"]!,keys,Profile,version,token) :
                            await catalog.GenerateAsync(Text(),Profile,Entry(),dependencies,version,token,form:form);
                        if (!await CurrentProjectAsync()) throw new ChoiceRequired("Project changed. Close and configure again.");
                        await jobs.SwitchToMainThreadAsync(token);
                        token.ThrowIfCancellationRequested();
                        catalog.Check(version);
                        ShowPreview(result,summary,Configure);
                    }
                    finally { body.IsEnabled=true; }
                },true);
            });
        }
        Configure();
        bool initializing=true;
        async System.Threading.Tasks.Task RefreshAsync(System.Threading.CancellationToken token)
        {
            ready=false;
            fields.Children.Clear();
            var profile=Profile;
            string selected=(string)profile["id"]!;
            var detected=project!.Select(descriptors,null,null);
            string source=!initializing?"request override":catalog.Profile!=null?"manual session":"detected";
            compatibility.Text=$"{selected} ({source}) · C# {profile["languageVersion"]} · {profile["serializer"]}"+
                "\nPack "+(catalog.Pack?.Id ?? selected)+
                "\nReferences "+string.Join(", ",profile["references"]!.Values<string>().Concat(profile["dependencies"]!.Values<string>()))+
                (selected==detected?"":"\nCompatibility with this target is unverified. Check references before using output.");
            if (catalog.Pack is PackGrant pack && !pack.Manifest["profiles"]!.Values<string>().Contains(selected))
                throw new ChoiceRequired("Incompatible profile. Change the profile or unload the pack.");
            if (!fixedEntry) await EntriesAsync(token);
            if (!fixedEntry && templates.SelectedIndex<0) return;
            form=dependencies || batch ? null : await catalog.FormAsync(Text(),profile,Entry(),version,token);
            token.ThrowIfCancellationRequested();
            if (form!=null) Options(fields,form);
            ready=true;
        }
        profiles.SelectionChanged+=(_,_)=> { if (!initializing && profiles.SelectedIndex>=0) Run(RefreshAsync); };
        Run(async token=>
        {
            await ChoicesAsync(token);
            context.Text=GenerationForm.Plain(project!.Project)+" · "+GenerationForm.Plain(project.Framework);
            bool selected=profiles.SelectedIndex>=0;
            var initial=selected ? RefreshAsync(token) : System.Threading.Tasks.Task.CompletedTask;
            initializing=false;
            await initial;
        });
    }

    private void ShowPreview(Preview result,string summary,Action configure)
    {
        ResetPanel();
        Title="API Emmet · Preview";
        System.Windows.Automation.AutomationProperties.SetName(details,"Generated source");
        var files=new ComboBox { ItemsSource=result.Files.Select(x=>x.Name).ToArray() };
        Field("Source ("+result.Files.Count+")",files);
        var metadata=new TextBox { IsReadOnly=true,Height=155,Text=summary+"\r\n"+result.Metadata,
            VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto };
        Field("Generation details",metadata);
        if (!result.Incomplete && result.Files.Count>0 && result.Files[0].Name!="Operation.cs")
            OutputActions(result.Files,metadata,false);
        files.SelectionChanged+=(_,_)=>
        {
            if (files.SelectedIndex>=0) details.Text=result.Files[files.SelectedIndex].Code;
        };
        panel.Children.Add(details);
        files.SelectedIndex=0;
        Button("Back",configure);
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
            result.Files.Count>1 ? "Review all companions. Copy individually or review a folder for create-new output." :
            result.Files.Count==0 ? "No source returned. Check dependencies and diagnostics." :
            safe ? "Review dependencies and referenced types before inserting. No files will be saved." :
            "No safe insertion point in the original editor.";
    }
}
