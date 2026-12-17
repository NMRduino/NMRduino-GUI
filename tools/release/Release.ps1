param([ValidateSet('Build','Draft','Verify')][string]$Mode='Build')
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot\..\..").Path
Set-Location $root
$repo='NMRduino/NMRduino-GUI'
$tag='3.41'
$stem="nmrduino-$tag-win64"
$win='NMRduino-Windows-Installer-v1.exe'
$pi='NMRduino-Pi-Installer-v12.zip'
$names=@($win,$pi,"$stem.zip")
$dist="$root\dist"
$out="$dist\$tag"
$notes='docs/release-3.41.md'
$utf=New-Object System.Text.UTF8Encoding($false)
function Check-Result([string]$step) {
    if ($LASTEXITCODE -ne 0) {throw "$step failed ($LASTEXITCODE)"}
}
function Hash-Asset([string]$file) {
    return (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash.ToLowerInvariant()
}
function Confirm-Assets {
    $expected=@(Get-Content "$out\SHA256SUMS.txt")
    if ($expected.Count -ne 3) {throw 'Expected three asset checksums'}
    foreach ($n in $names) {
        if ($expected -notcontains "$(Hash-Asset "$out\$n")  $n") {throw "Checksum mismatch for $n"}
    }
}
function Test-PrivateStrings([string]$file) {
    $bytes=[IO.File]::ReadAllBytes($file)
    $flat=[Text.Encoding]::ASCII.GetString($bytes).Replace([string][char]0,'')
    $patterns=@('[A-Za-z]:[\\/]Users[\\/]',('/work'+'space/'),('co'+'dex'),('chat'+'gpt'),('open'+'ai(?!r\.museum)'))
    foreach($p in $patterns){if($flat -match $p){throw "Review private path or attribution in $file"}}
}
if($Mode -eq 'Verify'){
    Confirm-Assets
    $temp=[IO.Path]::GetTempFileName()
    try {
        foreach($n in ($names+@('SHA256SUMS.txt'))){
            & curl.exe -fsSL --retry 2 --max-time 180 -o $temp "https://github.com/$repo/releases/download/$tag/$n"
            Check-Result $n
            if((Hash-Asset $temp) -ne (Hash-Asset "$out\$n")){throw "Public bytes differ for $n"}
            Write-Host "PASS $n"
        }
    } finally { Remove-Item -LiteralPath $temp -Force }
    exit 0
}
if($Mode -eq 'Draft'){
    Confirm-Assets
    $loggedIn=$false
    if(Get-Command gh.exe -ErrorAction SilentlyContinue){
        & gh.exe auth status --hostname github.com
        $loggedIn=($LASTEXITCODE -eq 0)
    }
    if(!$loggedIn){
        Start-Process "https://github.com/$repo/releases/new"
        Start-Process explorer.exe -ArgumentList ('"'+$out+'"')
        Start-Process notepad.exe -ArgumentList ('"'+$root+'\'+$notes+'"')
        Write-Host 'GitHub CLI is missing or not signed in. Use the browser instructions in docs/releasing.md.'
        exit 0
    }
    $commit=& gh.exe api "repos/$repo/commits/development" --jq .sha
    Check-Result 'Reading development'
    if ($commit -notmatch '^[0-9a-f]{40}$'){throw 'Could not identify the remote commit'}
    $tree=(& gh.exe api "repos/$repo/git/trees/${commit}?recursive=1" | Out-String | ConvertFrom-Json)
    Check-Result 'Reading source tree'
    if($tree.truncated){throw 'Incomplete Git tree'}
    $blobs=@{}
    foreach($entry in $tree.tree){if($entry.type -eq 'blob'){$blobs[$entry.path]=$entry.sha}}
    $list=Get-Content "$dist\source-files.txt" -Encoding UTF8
    $sha=[Security.Cryptography.SHA1]::Create()
    foreach($line in $list){
        $localHash,$rel=$line -split '  ',2
        if ((Hash-Asset "$root\$rel") -ne $localHash){throw "File changed after build: $rel"}
        $data=[IO.File]::ReadAllBytes((Join-Path $root $rel))
        $ok=$false
        foreach($pass in 1,2){
            if($pass -eq 2){
                if($data -contains 0){break}
                $data=$utf.GetBytes($utf.GetString($data).Replace("`r`n","`n"))
            }
            $header=[Text.Encoding]::ASCII.GetBytes("blob "+$data.Length+[char]0)
            $hex=[BitConverter]::ToString($sha.ComputeHash([byte[]]($header+$data))).Replace('-','').ToLowerInvariant()
            if($hex -eq $blobs[$rel]){$ok=$true;break}
        }
        if(!$ok){throw "Not the version pushed to development: $rel. Check GitHub Desktop first."}
    }
    $files=@(($names+@('SHA256SUMS.txt')) | ForEach-Object {Join-Path $out $_})
    & gh.exe release create $tag --repo $repo --target $commit --draft --title 'NMRduino GUI 3.41 for Windows 11 and Raspberry Pi' --notes-file $notes @files
    Check-Result 'Draft upload'
    Write-Host 'Draft created. Review and publish on GitHub when ready.'
    exit 0
}
if(Test-Path $out){throw 'Move the previous dist\3.41 folder aside before rebuilding.'}
$qt='C:\Qt\5.15.2\mingw81_64'
$mingw='C:\Qt\Tools\mingw810_64'
if($env:QT341){$qt=$env:QT341}
if($env:MINGW341){$mingw=$env:MINGW341}
$inno=$env:ISCC341
if(!$inno){
    $inno=@($env:ProgramFiles,${env:ProgramFiles(x86)},"$env:LOCALAPPDATA\Programs") |
      ForEach-Object {Get-ChildItem "$_\Inno Setup 7*\ISCC.exe" -ErrorAction SilentlyContinue} |
      Select-Object -First 1 -ExpandProperty FullName
}
if(!$inno){
    Add-Type -AssemblyName System.Windows.Forms
    $picker=New-Object Windows.Forms.OpenFileDialog
    $picker.Title='Locate the Inno Setup 7 compiler'
    $picker.Filter='Inno Setup compiler|ISCC.exe'
    if ($picker.ShowDialog() -ne 'OK'){throw 'Inno Setup compiler not selected'}
    $inno=$picker.FileName
}
$env:Path="$mingw\bin;$qt\bin;$env:Path"
if((& "$qt\bin\qmake.exe" -query QT_VERSION) -ne '5.15.2'){throw 'Expected Qt 5.15.2'}
if((& "$mingw\bin\g++.exe" -dumpmachine) -ne 'x86_64-w64-mingw32'){throw 'Expected MinGW x64'}
$stage=Join-Path $dist ('stage-'+[guid]::NewGuid().ToString('N'))
$dest="$stage\$stem"
$art="$stage\assets"
$launch="$stage\launcher"
$build="$stage\build"
New-Item -Type Directory -Force -Path $dest,$art,$build | Out-Null
$inputs=@('src','docs','tools/release','tools/raspberry-pi','tools/windows/launcher','README.md','CHANGELOG.md','LICENCE','Prepare-3.41.cmd','Upload-draft-3.41.cmd','Check-downloads-3.41.cmd')
$manifest=foreach ($path in $inputs){
    foreach($item in (Get-ChildItem -LiteralPath $path -File -Recurse)){
        $relative=$item.FullName.Substring($root.Length+1).Replace('\','/')
        if ($relative -match '(^|/)(build|Output|__pycache__)/|\.pro\.user|\.exe$|/Test\.txt$|/nmrduino-3.41-win64.zip$'){continue}
        "$(Hash-Asset $item.FullName)  $relative"
    }
}
$manifest | Set-Content "$dist\source-files.txt" -Encoding UTF8
Write-Host 'Building the 3.41 GUI...'
Push-Location $build
try{
    & "$qt\bin\qmake.exe" "$root\src\NMRduino.pro" -spec win32-g++ CONFIG+=release
    Check-Result 'qmake'
    & "$mingw\bin\mingw32-make.exe" -j4
    Check-Result 'MinGW'
} finally {Pop-Location}
$exe="$build\release\nmrduino.exe"
$info=[Diagnostics.FileVersionInfo]::GetVersionInfo($exe)
if($info.FileMajorPart -ne 3 -or $info.FileMinorPart -ne 41 -or $info.FileBuildPart -ne 0 -or $info.FilePrivatePart -ne 0){throw 'GUI version mismatch'}
Copy-Item -LiteralPath @($exe,"$root\LICENCE") -Destination $dest
foreach($dll in 'Qt5Core','Qt5Gui','Qt5Widgets','Qt5SerialPort','Qt5Svg'){Copy-Item "$qt\bin\$dll.dll" $dest}
foreach($dll in 'libwinpthread-1','libgcc_s_seh-1','libstdc++-6'){
    $found=@("$qt\bin\$dll.dll","$mingw\bin\$dll.dll") | Where-Object {Test-Path $_} | Select-Object -First 1
    if(!$found){throw "Cannot locate $dll"}
    Copy-Item $found $dest
}
foreach($plug in 'platforms\qwindows','styles\qwindowsvistastyle','imageformats\qsvg'){
    New-Item -ItemType Directory -Force -Path (Split-Path "$dest\$plug.dll")|Out-Null
    Copy-Item "$qt\plugins\$plug.dll" "$dest\$plug.dll"
}
foreach($f in (Get-ChildItem $dest -Recurse -File | Where-Object {$_.Extension -in '.dll','.exe'})){
    $dump=& "$mingw\bin\objdump.exe" -p $f.FullName
    Check-Result 'Dependency scan'
    if(!($dump -match 'pei-x86-64')){throw "Wrong architecture in $f"}
    foreach($line in $dump){
        if($line -match 'DLL Name:\s*(\S+)'){
            $lib=$Matches[1]
            if(!(Test-Path "$dest\$lib") -and !(Test-Path "$env:SystemRoot\System32\$lib") -and $lib -notmatch '^(api|ext)-ms-'){throw "Missing $lib for $f"}
        }
    }
    Test-PrivateStrings $f.FullName
}
Set-Content "$dest\qt.conf" -Encoding ASCII -Value "[Paths]`r`nPlugins=."
Copy-Item "$PSScriptRoot\notices" $dest -Recurse
Copy-Item "$PSScriptRoot\README.txt" $dest
Add-Type -AssemblyName System.IO.Compression.FileSystem
[IO.Compression.ZipFile]::CreateFromDirectory($dest,"$art\$stem.zip",[IO.Compression.CompressionLevel]::Optimal,$true)
Copy-Item "$root\tools\raspberry-pi\$pi" $art
New-Item -ItemType Directory -Path $launch | Out-Null
foreach($part in 'Build.cmd','Launcher.cs','Window.xaml','Setup.iss','logo.png','icon.ico','LICENCE'){
    Copy-Item "$root\tools\windows\launcher\$part" $launch
}
Copy-Item "$art\$stem.zip" $launch
$source=[IO.File]::ReadAllText("$launch\Launcher.cs")
if(!$source.Contains('__SEED_SHA256__')){throw 'Seed placeholder missing'}
$source=$source.Replace('__SEED_SHA256__',(Hash-Asset "$art\$stem.zip"))
[IO.File]::WriteAllText("$launch\Launcher.cs",$source,[Text.Encoding]::UTF8)
Push-Location $launch
try{
    & .\Build.cmd batch
    Check-Result 'Launcher build or self-test'
    if((Get-Content Test.txt -Raw) -notmatch '^PASS'){throw 'Missing self-test result'}
    Test-PrivateStrings "$launch\NMRduinoLauncher.exe"
    & $inno 'Setup.iss'
    Check-Result 'Inno Setup'
    Copy-Item "Output\$win" $art
}finally{Pop-Location}
Test-PrivateStrings "$art\$win"
$names | ForEach-Object {"$(Hash-Asset "$art\$_")  $_"} | Set-Content "$art\SHA256SUMS.txt" -Encoding ASCII
Move-Item $art $out
Confirm-Assets
Write-Host "Ready for review in $out"
Start-Process explorer.exe -ArgumentList ('"'+$out+'"')
