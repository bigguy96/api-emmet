using System;
using System.IO;
using System.Windows.Controls;
using ApiEmmet.VisualStudio.Backend;
using Microsoft.Win32;

namespace ApiEmmet.VisualStudio;

internal sealed partial class Workspace
{
    private void ManagePacks()
    {
        Title="API Emmet · Template packs";
        var root=new TextBox { IsReadOnly=true,Text=catalog.Pack?.Root ?? "" };
        Field("Dedicated pack root",root);
        status.Text="Authorize only a trusted directory. Valid templates can produce unsafe code.";
        PackGrant? candidate=null;
        Button("Select manifest",()=>
        {
            if (work!=null) return;
            var picker=new OpenFileDialog { Filter="Pack manifest|manifest.json",DereferenceLinks=false };
            if (picker.ShowDialog(this)!=true || Path.GetFileName(picker.FileName)!="manifest.json") return;
            root.Text=Path.GetDirectoryName(picker.FileName);
            candidate=null;
            details.Text="Authorize reading this directory and template subdirectories for validation? Review the manifest before loading.\n"+root.Text;
        });
        Button("Authorize and validate",()=>Run(async token=>
        {
            candidate=null;
            var result=await catalog.ValidatePackAsync(root.Text,true,version,token);
            token.ThrowIfCancellationRequested();
            candidate=result;
            details.Text=Display.Details(result.Manifest);
            status.Text="Review the pack. Loading replaces the active pack for this session. Generated code requires review.";
        },true));
        Button("Load or reload",()=>
        {
            if (candidate==null) { status.Text="Authorize and validate the selected root first."; return; }
            Run(async token=> { await catalog.SetPackAsync(candidate,version,token); Done(token); },true);
        });
        Button("Unload / built-ins",()=>Run(async token=> { await catalog.SetPackAsync(null,version,token); Done(token); },true));
        Loaded+=(_,_)=>Run(async token=>
        {
            var builtins=await catalog.ReadAsync("template/packs",new Newtonsoft.Json.Linq.JObject(),version,token);
            token.ThrowIfCancellationRequested();
            details.Text="Active custom pack\n"+(catalog.Pack==null?"None":Display.Details(catalog.Pack.Manifest))+
                "\nBuilt-in packs\n"+Display.Details(builtins);
        });
    }
}
