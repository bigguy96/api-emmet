param([switch]$Completion,[switch]$Intelligent,[switch]$Advanced)
$ErrorActionPreference='Stop'
$evidence=if($Advanced){'AdvancedEvidence'}elseif($Intelligent){'IntelligentEvidence'}elseif($Completion){'CompletionEvidence'}else{'ConsumerEvidence'}
$operations=if($Advanced){'customBatch','customBoth','customUpload','all','remote'}elseif($Intelligent){'GetWidget','Key','Bearer','Both','Either','Download','Create','Choose','Upload','Batch','Raw','Form'}elseif($Completion){'get','post','dto'}else{'get','post','put','delete','dto','dependencies','locations'}
$root=Join-Path $PSScriptRoot "ApiEmmet.VisualStudio.Tests/bin/Debug/net472/$evidence"
$projects=@()
foreach($target in 'net10','net472'){
    $framework=if($target -eq 'net10'){'net10.0'}else{'net472'}
    $language=if($target -eq 'net10'){'14'}else{'7.3'}
    $refs=if($target -eq 'net472'){
        '<ItemGroup><Reference Include="System.Net.Http"/><PackageReference Include="Microsoft.NETFramework.ReferenceAssemblies.net472" Version="1.0.3" PrivateAssets="all"/><PackageReference Include="Newtonsoft.Json" Version="13.0.4"/></ItemGroup>'
    }else{''}
    foreach($operation in $operations){
        $folder="csharp-$target/$operation"
        if($Advanced){
            $run=Split-Path -Leaf (Get-Content "$root/$folder/latest.txt" -First 1)
            if($run -notmatch '^[a-f0-9]{32}$'){throw 'Invalid evidence directory'}
            $folder+="/$run"
            if(!(Get-ChildItem "$root/$folder" -Filter *.cs)){throw 'No reviewed output'}
        }
        $project="$folder/$target-$operation.csproj"
        if(!$Advanced -and !(Test-Path "$root/$folder/0.cs")){throw 'Run GenerationTests or CompletionWorkflowTests first'}
        $type=if($operation -eq 'locations'){'Exe'}else{'Library'}
        if($Intelligent -and ($operation -in 'Raw','Upload' -or ($operation -in 'Both','Download' -and $target -eq 'net472'))){
            $type='Exe'
            Copy-Item "$PSScriptRoot/Loopback.cs.txt" "$root/$folder/Main.cs"
        }elseif($type -eq 'Exe'){
            Set-Content "$root/$folder/Main.cs" @'
using System;
using System.Net.Http;
class Program
{
    static void Main()
    {
        using(var client=new HttpClient { BaseAddress=new Uri("http://127.0.0.1:51839/") })
        {
            var result=ApiEmmet.Generated.ApiClient.GetLocationsAsync(client).GetAwaiter().GetResult();
            if(result==null) throw new Exception("Missing response");
            Console.WriteLine("GetLocations OK");
        }
    }
}
'@
        }
        Set-Content "$root/$project" @"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>$framework</TargetFramework>
    <LangVersion>$language</LangVersion>
    <DefineConstants>$(if($Intelligent){$operation})</DefineConstants>
    <OutputType>$type</OutputType>
  </PropertyGroup>
  $refs
</Project>
"@
        $projects+='<Project Path="'+$project+'"/>'
    }
}
Set-Content "$root/Consumers.slnx" (@('<Solution>')+$projects+@('</Solution>'))
dotnet build "$root/Consumers.slnx" -v:q
if($LASTEXITCODE){throw 'Independent compilation failed'}
if($Intelligent){
    foreach($target in 'net10','net472'){
        $framework=if($target -eq 'net10'){'net10.0'}else{'net472'}
        foreach($operation in 'Upload','Raw','Both','Download'){
            if($target -eq 'net10' -and $operation -in 'Both','Download'){continue}
            & "$root/csharp-$target/$operation/bin/Debug/$framework/$target-$operation.exe"
            if($LASTEXITCODE){throw "Loopback failed $target $operation"}
            "Loopback passed $target $operation"
        }
    }
}
