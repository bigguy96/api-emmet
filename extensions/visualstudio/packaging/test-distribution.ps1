# Run from the root after distribution.mjs. Mutate only disposable copies.
$ErrorActionPreference='Stop'
$dir='artifacts/distribution'
$record="$dir/release-artifact-manifest.json"
$verifier='extensions/vscode/scripts/verify-distribution.mjs'
$work=New-Item -ItemType Directory "artifacts/check-$([guid]::NewGuid())"
foreach($item in (Get-Content -Raw $record | ConvertFrom-Json).artifacts) {
    $name=Split-Path $item.path -Leaf
    node $verifier $record $item.path
    if($LASTEXITCODE){throw 'Invalid control'}
    $prefix=if($item.version -eq '0.1.0'){'extension/'}else{''}
    $template='backend/Templates/CSharp/csharp-inline.sbn'
    $exe='backend/ApiEmmet.Server.exe'
    $cases=@{
        noExe=$exe; modifiedExe=$exe; noRuntime='backend/coreclr.dll'
        noTemplate=$template; modifiedTemplate=$template; badTemplate='backend/Templates/CSharp472/manifest.json'
        badEntry='../invalid'; duplicate=$exe; conflict=$exe.ToUpperInvariant()
        probe='EmmetProbe.dll'; badManifest='extension.vsixmanifest'; architecture='extension.vsixmanifest'
        truncated=''
    }
    foreach($case in $cases.Keys){
        $path=Join-Path $work.FullName 'copy.vsix'
        Copy-Item -LiteralPath $item.path -Destination $path -Force
        if($case -eq 'truncated'){
            $stream=[IO.File]::OpenWrite($path)
            try{$stream.SetLength(1024)}finally{$stream.Dispose()}
        }else{
            $zip=[IO.Compression.ZipFile]::Open($path,'Update')
            try{
                $key=$cases[$case]
                if($key -ne 'extension.vsixmanifest'){$key=$prefix+$key}
                $value='synthetic'
                if($case -notin 'probe','badEntry','duplicate','conflict'){
                    $entry=$zip.GetEntry($key)
                    if(!$entry){throw "Missing control $key"}
                    if($case -eq 'architecture'){
                        $reader=[IO.StreamReader]::new($entry.Open())
                        try{$xml=$reader.ReadToEnd()}finally{$reader.Dispose()}
                        $value=$xml.Replace('amd64','arm64').Replace('win32-x64','win32-arm64')
                        if($value -eq $xml){throw 'Missing architecture'}
                    }
                    $entry.Delete()
                }
                if(!$case.StartsWith('no')){
                    $writer=[IO.StreamWriter]::new($zip.CreateEntry($key).Open())
                    try{$writer.Write($value)}finally{$writer.Dispose()}
                }
            }finally{$zip.Dispose()}
        }
        node $verifier $record $path $name *> "$work/$name-$case.log"
        if(!$LASTEXITCODE){throw "Accepted $case"}
        "$name rejected $case"
    }
    node $verifier $record $item.path
    if($LASTEXITCODE){throw 'Final verification failed'}
}
