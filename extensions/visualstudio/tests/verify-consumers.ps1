param([switch]$Completion)
$ErrorActionPreference='Stop'
$evidence=if($Completion){'CompletionEvidence'}else{'ConsumerEvidence'}
$operations=if($Completion){'get','post','dto'}else{'get','post','put','delete','dto','dependencies','locations'}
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
        $project="$folder/$target-$operation.csproj"
        if(!(Test-Path "$root/$folder/0.cs")){throw 'Run GenerationTests or CompletionWorkflowTests first'}
        $type=if($operation -eq 'locations'){'Exe'}else{'Library'}
        if($type -eq 'Exe'){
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
