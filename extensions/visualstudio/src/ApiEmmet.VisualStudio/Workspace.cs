using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using ApiEmmet.VisualStudio.Backend;
using Microsoft.Win32;
using Microsoft.VisualStudio.Shell;
using Newtonsoft.Json.Linq;

namespace ApiEmmet.VisualStudio;

internal sealed partial class Workspace : Window
{
    private readonly Microsoft.VisualStudio.Threading.JoinableTaskFactory jobs;
    private readonly Catalog catalog;
    private readonly int command;
    private readonly long version;
    private readonly DockPanel panel=new() { Margin=new Thickness(16) };
    private readonly WrapPanel actions=new();
    private readonly TextBlock status=new() { TextWrapping=TextWrapping.Wrap, Margin=new Thickness(5) };
    private readonly TextBox details=new() { IsReadOnly=true, FontFamily=new FontFamily("Consolas"),
        VerticalScrollBarVisibility=ScrollBarVisibility.Auto, HorizontalScrollBarVisibility=ScrollBarVisibility.Auto };
    private readonly ComboBox aliases=new(), profiles=new(), templates=new();
    private CancellationTokenSource? work;
    private bool closed;
    private JObject[] descriptors=Array.Empty<JObject>();

    private readonly ProjectReader reader;
    private ProjectContext? project;
    internal async Task<bool> CurrentProjectAsync() =>
        project!=null && project.Matches(await reader.ReadAsync(CancellationToken.None));

    internal Workspace(Microsoft.VisualStudio.Threading.JoinableTaskFactory jobs,Catalog catalog,int command,EditorTarget? target,ProjectReader reader)
    {
        this.reader=reader;
        this.target=target;
        this.jobs=jobs;
        this.catalog=catalog;
        this.command=command;
        version=catalog.Revision;
        Title="API Emmet";
        Owner=Application.Current.MainWindow;
        WindowStartupLocation=WindowStartupLocation.CenterOwner;
        Width=Math.Min(920,SystemParameters.WorkArea.Width);
        Height=Math.Min(680,SystemParameters.WorkArea.Height);
        Content=panel;
        AutomationProperties.SetLiveSetting(status,AutomationLiveSetting.Polite);
        AutomationProperties.SetName(details,command switch
        {
            4 => "Local specification authorization and file path",
            5 => "Loaded API details",
            18 => "Template pack details",
            _ => "API Emmet details"
        });
        Add(panel,status,Dock.Bottom);
        Add(panel,actions,Dock.Bottom);
        Button("Close",Close,true);
        aliases.ItemsSource=catalog.Aliases;
        aliases.SelectedIndex=0;
        Closed+=(_,_)=> { closed=true; work?.Cancel(); };
        Closing+=(_,e)=> { if (writing) { e.Cancel=true; work?.Cancel(); } };
    }

    internal void Open()
    {
        using var registration=catalog.Lifetime.Register(()=>
            jobs.RunAsync(async ()=>
            {
                await jobs.SwitchToMainThreadAsync(alwaysYield:true);
                if (!closed) Close();
            }).FileAndForget("ApiEmmet/Close"));
        catalog.Check(version);
        if (command==4)
        {
            var picker=new OpenFileDialog { Title="Select a local specification to authorize for reading",
                Filter="OpenAPI (*.json, *.yaml, *.yml)|*.json;*.yaml;*.yml", DereferenceLinks=false,
                CheckFileExists=true, Multiselect=false };
            if (picker.ShowDialog(Owner)!=true || closed || catalog.Lifetime.IsCancellationRequested) return;
            var file=picker.FileName;
            var name=new TextBox { MaxLength=64 };
            Field("Unique API alias",name);
            details.Text="Authorize reading and explicit reloads of this local file until restart or solution close?\r\n\r\n"+file;
            LocalFile? pin=null;
            Closed+=(_,_)=>pin?.Dispose();
            var load=Button("Authorize and load",()=>Run(async token=>
            {
                await catalog.LoadAsync(name.Text,file,true,token);
                Done(token);
            },true));
            load.IsEnabled=false;
            Loaded+=(_,_)=>Run(async token=>
            {
                // Pin the picker selection before offering the second, explicit grant.
                var lease=await Task.Run(()=>LocalFile.Open(file,16*1024*1024,null),token);
                if (token.IsCancellationRequested) { lease.Dispose(); return; }
                pin=lease;
                load.IsEnabled=true;
            });
        }
        else if (command is 6 or 7)
        {
            Field("Loaded API",aliases);
            Button(command==6?"Reload":"Unload",()=>Run(async token=>
            {
                string alias=(string)aliases.SelectedItem;
                if (command==6 && catalog.Remote(alias) is string url)
                {
                    if (MessageBox.Show(this,"Authorize another HTTPS request to\n"+url,"API Emmet",
                        MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes) return;
                    await catalog.RemoteAsync(alias,url,true,true,token);
                }
                else if (command==6) await catalog.ReloadAsync(alias,token);
                else await catalog.UnloadAsync(alias,token);
                Done(token);
            },true));
        }
        else if (command==5)
        {
            Loaded+=(_,_)=>Run(async token=>
            {
                var items=catalog.Summaries();
                foreach(var item in items)
                {
                    if (catalog.Supports("dtoGeneration"))
                        item["schemaCount"]=(await catalog.PageAsync(true,(string)item["api"]!["alias"]!,"","",0,version,token)).Total;
                }
                token.ThrowIfCancellationRequested();
                details.Text=Display.Details(new JArray(items));
            });
        }
        else if (command==18) ManagePacks();
        else if (command==20) Scaffold();
        else if (command==19)
        {
            var url=new TextBox { MaxLength=2048 };
            var alias=new TextBox { MaxLength=64 };
            Field("HTTPS URL",url);
            Field("API alias",alias);
            Button("Review destination",()=>
            {
                var address=Catalog.NormalizeHttps(url.Text);
                string name=alias.Text;
                if (MessageBox.Show(this,"Authorize one HTTPS request for "+GenerationForm.Plain(name)+"?\n"+address+
                    "\nOnly approve a trusted destination. It may resolve to a private network.","API Emmet",
                    MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes) return;
                Run(async token=> { await catalog.RemoteAsync(name,address,false,true,token); Done(token); },true);
            });
        }
        else if (command is 12 or 13) Settings();
        else if (command is 14 or 15) Expansion();
        else Browse(command is 10 or 11 or 16);
        panel.Children.Add(details);
        ShowDialog();
    }

    private void Done(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        Close();
    }

    private static void Add(DockPanel host,UIElement item,Dock dock=Dock.Top)
    {
        DockPanel.SetDock(item,dock);
        host.Children.Add(item);
    }

    private void Field(string label,Control control)
    {
        var row=new DockPanel { Margin=new Thickness(0,3,0,3) };
        row.Children.Add(new Label { Content=label,Target=control,Width=175 });
        System.Windows.Automation.AutomationProperties.SetName(control,label);
        row.Children.Add(control);
        Add(panel,row);
    }

    private Button Button(string caption,Action action,bool cancel=false)
    {
        var button=new Button { Content=caption, IsCancel=cancel, Margin=new Thickness(3), Padding=new Thickness(10,5,10,5) };
        button.Click+=(_,_)=>
        {
            try { action(); }
            catch (Exception ex) { if (!closed) status.Text=Display.Error(ex); }
        };
        actions.Children.Add(button);
        return button;
    }

    // Event boundary. Only the current operation may publish a result or error.
    private void Run(Func<CancellationToken,Task> operation,bool exclusive=false) =>
        jobs.RunAsync(()=>RunAsync(operation,exclusive)).FileAndForget("ApiEmmet/Dialog");

    private async Task RunAsync(Func<CancellationToken,Task> operation,bool exclusive)
    {
        if (closed) return;
        work?.Cancel();
        using var active=CancellationTokenSource.CreateLinkedTokenSource(catalog.Lifetime,target?.Token ?? CancellationToken.None);
        work=active;
        var enabled=actions.Children.Cast<Button>().Where(b=>b.IsEnabled).ToArray();
        var rows=panel.Children.OfType<DockPanel>().Where(r=>r.IsEnabled).ToArray();
        if (exclusive)
        {
            foreach(Button b in actions.Children) b.IsEnabled=b.IsCancel;
            foreach(UIElement row in panel.Children) if (row is DockPanel) row.IsEnabled=false;
        }
        status.Text="Working… Close to cancel.";
        try
        {
            active.Token.ThrowIfCancellationRequested();
            await operation(active.Token);
            if (!closed && active==work && status.Text.StartsWith("Working",StringComparison.Ordinal)) status.Text="";
        }
        catch (Exception ex)
        {
            if (!closed && active==work) status.Text=ex is OperationCanceledException
                ? "Context changed. Close and try again." : Display.Error(ex);
        }
        finally
        {
            if (active==work)
            {
                work=null;
                if (!closed && exclusive)
                {
                    foreach(var b in enabled) if (actions.Children.Contains(b)) b.IsEnabled=true;
                    foreach(var row in rows) if (panel.Children.Contains(row)) row.IsEnabled=true;
                }
            }
        }
    }

    private JObject Profile => descriptors[profiles.SelectedIndex];

    private async Task ChoicesAsync(CancellationToken token)
    {
        var available=await catalog.ProfilesAsync(version,token);
        token.ThrowIfCancellationRequested();
        descriptors=available;
        profiles.ItemsSource=available.Select(d=>d["id"]!.ToString()).ToArray();
        if (command is not (12 or 13))
        {
            project=await reader.ReadAsync(token);
            token.ThrowIfCancellationRequested();
        }
        var selected=project?.Select(available,null,catalog.Profile) ?? catalog.Profile;
        if (selected!=null) profiles.SelectedItem=selected;
        else status.Text="Select the target generation profile. Automatic selection needs one supported target and an unambiguous owner.";
    }

    private async Task EntriesAsync(CancellationToken token)
    {
        var names=await catalog.TemplatesAsync(Profile,version,token);
        token.ThrowIfCancellationRequested();
        templates.ItemsSource=names;
        templates.SelectedItem=catalog.Template;
        if (templates.SelectedIndex<0 && names.Length!=0) templates.SelectedIndex=0;
        if (names.Length==0) status.Text="No operation templates for this profile. Change the active pack.";
        details.Text=Display.Details(Profile);
    }

    private void Settings()
    {
        Field("Generation profile",profiles);
        Button("Use automatic profile",()=> { catalog.Configure(version,null,catalog.Template); Close(); });
        Field("Built-in entry",templates);
        profiles.SelectionChanged+=(_,_)=> { if (!closed && profiles.SelectedIndex>=0) Run(EntriesAsync); };
        Button("Use for session",()=>
        {
            if (work!=null || profiles.SelectedIndex<0 || templates.SelectedIndex<0) return;
            catalog.Configure(version,(string)profiles.SelectedItem,(string)templates.SelectedItem);
            Close();
        });
        Loaded+=(_,_)=>Run(ChoicesAsync);
    }

    private void Browse(bool schemas)
    {
        var query=new TextBox { MaxLength=256 };
        var method=new ComboBox { ItemsSource=new[]{"","GET","POST","PUT","PATCH","DELETE","HEAD","OPTIONS","TRACE","CONNECT","QUERY"},SelectedIndex=0 };
        var list=new ListBox { Height=155 };
        Field("API alias",aliases);
        Field(schemas?"Schema name":"Endpoint search",query);
        if (!schemas) Field("HTTP method",method);
        Field(schemas?"Schemas":"Endpoints",list);
        int offset=0;
        JObject[] rows=Array.Empty<JObject>();
        Button previous=null!,next=null!,generate=null!;
        previous=Button("Previous",()=>Search(offset-Catalog.PageSize));
        next=Button("Next",()=>Search(offset+Catalog.PageSize));
        generate=Button(schemas?"Generate DTO":command==17?"Generate dependencies":"Generate",()=>
        {
            if (list.SelectedIndex<0 || work!=null) return;
            var row=rows[list.SelectedIndex];
            ThreadHelper.ThrowIfNotOnUIThread();
            Generate(row);
        });
        generate.IsEnabled=false;
        var selected=new System.Collections.Generic.SortedSet<string>(StringComparer.Ordinal);
        var selection=new TextBox { IsReadOnly=true,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto };
        if (schemas)
        {
            Field("Batch selection",selection);
            Button("Add / remove",()=>
            {
                if (list.SelectedIndex<0 || work!=null) return;
                var key=(string)rows[list.SelectedIndex]["key"]!;
                if (!selected.Remove(key))
                {
                    if (selected.Count>=64) throw new ChoiceRequired("Select up to 64 schemas.");
                    selected.Add(key);
                }
                selection.Text=string.Join(", ",selected);
            });
            void Batch(bool all)
            {
                if (work!=null || aliases.SelectedIndex<0) return;
                if (!all && selected.Count==0) throw new ChoiceRequired("Add schemas to the batch first.");
                Generate(new JObject { ["alias"]=(string)aliases.SelectedItem,["batch"]=true,
                    ["schemas"]=all?null:new JArray(selected) });
            }
            Button("Generate selected",()=>Batch(false));
            Button("Generate all",()=>Batch(true));
        }
        void Search(int start)
        {
            offset=start;
            list.ItemsSource=null;
            details.Clear();
            generate.IsEnabled=previous.IsEnabled=next.IsEnabled=false;
            Run(async token=>
            {
                await Task.Delay(250,token);
                var result=await catalog.PageAsync(schemas,(string)aliases.SelectedItem,query.Text,
                    (string)method.SelectedItem,start,version,token);
                token.ThrowIfCancellationRequested();
                rows=result.Rows;
                list.ItemsSource=rows.Select(r=>schemas ? (string?)r["name"] :
                    $"{r["identity"]!["method"]}  {r["identity"]!["path"]}   {r["identity"]!["operationId"]}   {r["summary"]}").ToArray();
                previous.IsEnabled=start>0;
                next.IsEnabled=start+rows.Length<result.Total;
                status.Text=$"{start+Math.Min(rows.Length,1)}–{start+rows.Length} of {result.Total}"+
                    (result.Total==200?" · Refine search for further matches":"");
            });
        }
        aliases.SelectionChanged+=(_,_)=> { selected.Clear(); selection.Clear(); Search(0); };
        query.TextChanged+=(_,_)=>Search(0);
        method.SelectionChanged+=(_,_)=>Search(0);
        list.SelectionChanged+=(_,_)=>
        {
            generate.IsEnabled=false;
            if (list.SelectedIndex<0) return;
            details.Clear();
            Run(async token=>
            {
                var result=await catalog.InspectAsync(rows[list.SelectedIndex],version,token);
                token.ThrowIfCancellationRequested();
                details.Text=Display.Details(result);
                generate.IsEnabled=catalog.CanGenerate && (schemas || command==17 || result["endpoint"] is JObject);
                if (!generate.IsEnabled) status.Text="Unsupported generation. Review diagnostics above.";
            });
        };
        Loaded+=(_,_)=>Search(0);
    }

    private readonly EditorTarget? target;
    internal string? Insertion { get; private set; }

}
