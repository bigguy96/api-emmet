param([Parameter(Mandatory)][ValidateSet('Gate','Native')][string]$Driver)
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot/../../../..").Path
$folder=Join-Path $root 'artifacts/Gate'
if(Test-Path -LiteralPath $folder){throw 'Use a fresh checkout. The disposable Gate folder already exists.'}
New-Item -ItemType Directory -Path "$folder/App","$folder/Probe" | Out-Null
Copy-Item "$root/extensions/visualstudio/experiments/EmmetProbe/*" -Include *.cs,*.vsct,*.vsixmanifest,*.csproj -Destination "$folder/Probe"
$project="$folder/Probe/EmmetProbe.csproj"
$includes=@'
    <Reference Include="System.Xaml" />
    <Compile Include="../../../extensions/visualstudio/tests/Host/Gate.cs" />
    <Compile Include="../../../extensions/visualstudio/tests/Host/Native.cs" />
'@
$xml=Get-Content -Raw -LiteralPath $project
Set-Content $project $xml.Replace('    <Compile Include="**',"$includes" + [Environment]::NewLine + '    <Compile Include="**')
$probe=Get-Content -Raw -LiteralPath "$folder/Probe/Probe.cs"
Set-Content "$folder/Probe/Probe.cs" $probe.Replace('sealed class Probe','sealed partial class Probe').Replace('RunAsync(ReplaceAsync)',"RunAsync($($Driver)Async)")
Set-Content "$folder/App/Gate.csproj" '<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>'
Set-Content "$folder/App/Other.cs" 'class Other {}'
Set-Content "$folder/App/MvpEditor.cs" -Encoding utf8BOM -Value @('class Demo','{','    api:dispatch:get:fetch_dispatch:csharp-service // Ω','}')
Push-Location $folder
try {
    foreach($name in 'HostTest','Switch'){
        dotnet new sln --format sln -n $name
        if($LASTEXITCODE){throw 'Could not create test solution'}
    }
    dotnet sln HostTest.sln add App/Gate.csproj
    if($LASTEXITCODE){throw 'Could not add synthetic project'}
} finally { Pop-Location }
