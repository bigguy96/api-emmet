param([string]$Configuration='Debug')
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$root=(Resolve-Path "$PSScriptRoot\..\..\..").Path
$folder=Join-Path $root 'artifacts\visualstudio'
$project=Join-Path $PSScriptRoot "..\src\ApiEmmet.VisualStudio\bin\$Configuration"
$archive=(Resolve-Path "$project\ApiEmmet.VisualStudio.vsix").Path
$stageName=([xml](Get-Content -Raw "$folder\Stage.props")).Project.PropertyGroup.Stage.Replace('$(MSBuildThisFileDirectory)','').TrimEnd('\')
if ($stageName -notmatch '^stage-[a-zA-Z0-9]+$') {throw 'Invalid stage'}
$stage=Join-Path $folder $stageName
$zip=[IO.Compression.ZipFile]::OpenRead($archive)
function Read-ArchiveText([string]$name) {
    $reader=[IO.StreamReader]::new($zip.GetEntry($name).Open())
    try {return $reader.ReadToEnd()} finally {$reader.Dispose()}
}
try {
    $files=@{}
    foreach ($entry in $zip.Entries) {
        $name=$entry.FullName
        if ($name -match 'EmmetProbe|HttpsFixture|AdvancedEvidence|/Fixtures/|/testhost|/launchSettings|/appsettings|/Microsoft\.VisualStudio\.Shell\.' -or
            ($name -match '\.exe$' -and $name -notin @('backend/ApiEmmet.Server.exe','backend/createdump.exe'))) {throw "Development file $name"}
        if ($files.ContainsKey($name) -or $name -match '(^|/)\.\.?/|\\|%|:|(^|/)\.|\.pdb$|\.cs$|\.config$|\.pem$|\.pfx$|\.cer$|\.crt$|\.p12$|\.key$') {throw "Unsafe entry $name"}
        if ($name -notmatch '^(visual-studio-installation-guide\.md|extension\.vsixmanifest|ApiEmmet\.VisualStudio\.(dll|pkgdef)|\[Content_Types\]\.xml|manifest\.json|catalog\.json|backend/.+|ThirdPartyNotices/.+)$') {throw "Unexpected entry $name"}
        if ($name -match '^(backend|ThirdPartyNotices)/') {
            $source=Join-Path $stage $name
            $stream=$entry.Open()
            try { $digest=(Get-FileHash -InputStream $stream).Hash } finally {$stream.Dispose()}
            if ($digest -ne (Get-FileHash -LiteralPath $source).Hash) {throw "Changed entry $name"}
        }
        if ($name -match '\.(json|sbn|txt|xml|pkgdef|vsixmanifest)$' -and
            (Read-ArchiveText $name) -match '-----BEGIN .*PRIVATE KEY-----|github_pat_\w{50}|C:\\Users\\|SYNTHETIC_|synthetic-(access|jwt)') {throw "Unexpected sensitive text in $name"}
        if ($name -match '^(ApiEmmet\.VisualStudio|backend/ApiEmmet\.[^/]+)\.dll$') {
            $reader=[IO.BinaryReader]::new($entry.Open())
            try { $bytes=$reader.ReadBytes([int]$entry.Length) } finally { $reader.Dispose() }
            $content=[Text.Encoding]::ASCII.GetString($bytes).Replace([string][char]0,'')
            if ($content -match 'EmmetProbe|HttpsFixture|AdvancedEvidence|SYNTHETIC_HIDDEN|synthetic-(access|jwt)|[A-Z]:\\Users\\') {throw "Development content in $name"}
        }
        $files[$name]=$true
    }
    foreach ($file in Get-ChildItem -LiteralPath $stage -Recurse -File) {
        $key=$file.FullName.Substring($stage.Length+1).Replace('\','/')
        if ($key -ne 'backend.sha256' -and !$files[$key]) {throw "Missing $key"}
    }
    foreach ($key in 'backend/ApiEmmet.Server.exe','backend/coreclr.dll','backend/ApiEmmet.Server.deps.json',
        'backend/ApiEmmet.Server.runtimeconfig.json','ApiEmmet.VisualStudio.dll','ThirdPartyNotices/index.json') {
        if (!$files[$key]) {throw "Missing $key"}
    }
    foreach ($pack in 'CSharp','CSharp472') {
        foreach ($file in Get-ChildItem "$root\src\ApiEmmet.Core\Templates\$pack" -Recurse -File) {
            $key='backend/Templates/'+$file.FullName.Substring("$root\src\ApiEmmet.Core\Templates\".Length).Replace('\','/')
            if (!$files[$key]) {throw "Missing template $key"}
        }
    }
    $notices=Read-ArchiveText 'ThirdPartyNotices/index.json' | ConvertFrom-Json
    foreach ($library in $notices.PSObject.Properties) {
        foreach ($license in $library.Value) {if (!$files["ThirdPartyNotices/$license"]) {throw 'Missing notice'}}
    }
    if (!$files['visual-studio-installation-guide.md']) {throw 'Missing installation guide'}
    $manifest=[xml](Read-ArchiveText 'extension.vsixmanifest')
    if ($manifest.PackageManifest.Metadata.Identity.Version -ne '0.5.0' -or
        $manifest.PackageManifest.Installation.InstallationTarget.Version -ne '[18.0,)' -or
        $manifest.PackageManifest.Installation.InstallationTarget.ProductArchitecture -ne 'amd64' -or
        $manifest.PackageManifest.Metadata.Identity.Id -ne 'ApiEmmet.VisualStudio.2BBC0FAD-3852-45BA-A71F-866D20C17615') {throw 'Incorrect extension identity'}
    if (!($manifest.PackageManifest.Assets.Asset | Where-Object { $_.Type -eq 'Microsoft.VisualStudio.MefComponent' -and $_.Path -eq 'ApiEmmet.VisualStudio.dll' })) {throw 'Missing MEF registration'}
    $pkgdef=Read-ArchiveText 'ApiEmmet.VisualStudio.pkgdef'
    if (!$pkgdef.Contains('152112cc-85fd-4fbf-9643-c870e5109116') -and !$pkgdef.Contains('152112CC-85FD-4FBF-9643-C870E5109116')) {throw 'Missing settings registration'}
    if (!$pkgdef.Contains('$PackageFolder$\ApiEmmet.VisualStudio.dll') -or !$pkgdef.Contains('Menus.ctmenu') -or
        !$pkgdef.Contains('AllowsBackgroundLoad')) {throw 'Invalid registration'}
    $runtime=Read-ArchiveText 'backend/ApiEmmet.Server.runtimeconfig.json' | ConvertFrom-Json
    if ($runtime.runtimeOptions.includedFrameworks.version -notlike '10.*') {throw 'Missing .NET 10 runtime'}
    $zip.Entries.Count
} finally { $zip.Dispose() }
$target=Join-Path $folder 'ApiEmmet.VisualStudio-advanced-customization-win-x64.vsix'
Copy-Item -LiteralPath $archive -Destination $target
(Get-Item $target).Length
(Get-FileHash $target).Hash
