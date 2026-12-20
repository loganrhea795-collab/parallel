[CmdletBinding()]
param(
    [switch]$QA,
    [switch]$NativeTest
)

$ErrorActionPreference = 'Stop'
if ($NativeTest) { $QA = $true }
$build = Join-Path $PSScriptRoot 'build'
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Get-ChildItem "$env:ProgramFiles\dotnet\sdk\*\Roslyn\bincore\csc.dll" |
    Sort-Object LastWriteTime -Descending | Select-Object -First 1
if (!$compiler) { throw 'Install an x64 .NET SDK before building Parallel.' }
if (!(Test-Path "$framework\mscorlib.dll")) { throw 'The .NET Framework 4.8 runtime is required.' }

$version = '1.0.4402.50'
$sha256 = 'CE932A5FC2E49A050839434EEC3D31F8FF0B7CB8E2FFCC79CB541B256F4B1F2B'
$zip = Join-Path $build 'webview.zip'
$sdk = Join-Path $build "WebView2-$version"
New-Item -ItemType Directory -Path $build -Force | Out-Null
if (!(Test-Path $zip)) {
    $url = "https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/$version/microsoft.web.webview2.$version.nupkg"
    Invoke-WebRequest -UseBasicParsing $url -OutFile $zip
}
if ((Get-FileHash $zip -Algorithm SHA256).Hash -ne $sha256) {
    throw 'WebView2 SDK checksum mismatch. Remove build\webview.zip and retry.'
}
Expand-Archive -LiteralPath $zip -DestinationPath $sdk -Force

$target = if ($QA) { 'Parallel.Tests.exe' } else { 'Parallel.exe' }
$exe = Join-Path $build $target
Push-Location (Join-Path $PSScriptRoot 'src')
try {
    $options = @(
        '/nologo', '/noconfig', '/nostdlib+', '/target:winexe', '/platform:x64',
        '/optimize+', '/deterministic', '/langversion:latest', '/codepage:65001',
        "/out:$exe", '/win32manifest:app.manifest', '/win32icon:Parallel.ico'
    )
    if ($QA) { $options += '/define:QA' }
    $libraries = @(
        'mscorlib', 'System', 'System.Core', 'System.Management', 'System.Drawing',
        'System.Windows.Forms', 'System.Net.Http', 'System.Web.Extensions', 'System.Web',
        'System.Xml', 'System.Runtime', 'System.IO.Compression', 'System.IO.Compression.FileSystem',
        'System.Threading.Tasks', 'System.Collections', 'System.IO', 'System.ObjectModel',
        'System.Runtime.Serialization', 'System.Security'
    )
    foreach ($lib in $libraries) { $options += "/r:$framework\$lib.dll" }
    foreach ($component in 'Core', 'WinForms') {
        $dll = "Microsoft.Web.WebView2.$component.dll"
        $options += "/r:$sdk\lib\net462\$dll"
        $options += "/resource:$sdk\lib\net462\$dll,$dll"
    }
    $options += "/resource:$sdk\runtimes\win-x64\native\WebView2Loader.dll,Loader"
    Get-ChildItem ui -File | Sort-Object Name | ForEach-Object {
        $options += "/resource:ui\$($_.Name),ui.$($_.Name)"
    }
    $options += @('Host.cs', 'Native.cs', 'Sessions.cs')
    if ($QA) { $options += 'QA.cs' }
    & dotnet $compiler.FullName @options
    if ($LASTEXITCODE -ne 0) { throw 'Compilation failed.' }
} finally {
    Pop-Location
}

if ($QA) {
    $argsForTest = @{}
    if ($NativeTest) { $argsForTest.ArgumentList = '--native' }
    $process = Start-Process -FilePath $exe -WindowStyle Hidden -PassThru @argsForTest
    if (!$process.WaitForExit(90000)) { throw 'Test run timed out. Check build\parallel-test-data.' }
    $log = Join-Path $build 'parallel-test-data\qa.txt'
    if (Test-Path $log) { Get-Content -LiteralPath $log }
    if ($process.ExitCode -ne 0 -or !(Test-Path $log) -or (Get-Content $log -Tail 1) -ne 'done') {
        throw 'Tests failed. Inspect build\parallel-test-data\error.log.'
    }
} else {
    $hash = (Get-FileHash $exe -Algorithm SHA256).Hash.ToLowerInvariant()
    "$hash  Parallel.exe" | Set-Content -Encoding ASCII -LiteralPath "$exe.sha256"
    Get-Item $exe | Select-Object FullName, Length
    Write-Host "SHA-256  $hash"
}
