# Read-only check for the installed Windows x64 edition. No network or app launch.
param([string]$Root=$PSScriptRoot)
$ErrorActionPreference='Stop'
$Root=(Resolve-Path -LiteralPath $Root).Path
$script:errorsFound=0
function Report-Component([bool]$Good,[string]$Name,[switch]$Optional) {
    if($Good){Write-Output "[OK] $Name"}
    elseif($Optional){Write-Output "[OPTIONAL] $Name"}
    else{$script:errorsFound++; Write-Output "[MISSING] $Name"}
}
$arch=if($env:PROCESSOR_ARCHITEW6432){$env:PROCESSOR_ARCHITEW6432}else{$env:PROCESSOR_ARCHITECTURE}
$build=[int](Get-ItemPropertyValue 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion' CurrentBuildNumber)
Report-Component ($arch -eq 'AMD64' -and $build -ge 17763) "Windows x64 build >= 17763 (found $arch, $build)"
$exe=Join-Path $Root 'App\HonestlyTUN.exe'
Report-Component ((Test-Path -LiteralPath $exe) -and (Get-Item -LiteralPath $exe).VersionInfo.FileVersion -eq '2.8.7.0') 'Honestly TUN 2.8.7'
$files=@('HonestlyCodex.exe','HonestlyCodex.dll','HonestlyCodex.runtimeconfig.json','HonestlyCodex.deps.json','HonestlyTUN.dll','HonestlyTUN.runtimeconfig.json','HonestlyTUN.deps.json','NAudio.Core.dll','NAudio.Wasapi.dll','Microsoft.Windows.SDK.NET.dll','WinRT.Runtime.dll','Media\intro.frames.zip','Microsoft.Web.WebView2.Core.dll','Microsoft.Web.WebView2.WinForms.dll')
foreach($f in $files){Report-Component (Test-Path -LiteralPath (Join-Path $Root "App\$f") -PathType Leaf) $f}
$programs=if($env:ProgramW6432){$env:ProgramW6432}else{$env:ProgramFiles}
if(!(Test-Path -LiteralPath (Join-Path $Root 'App\coreclr.dll'))){
    foreach($runtime in 'Microsoft.NETCore.App','Microsoft.WindowsDesktop.App'){
        $versions=@(Get-ChildItem -LiteralPath "$programs\dotnet\shared\$runtime" -Directory -ErrorAction SilentlyContinue | Where-Object Name -Match '^10\.0\.\d+$')
        Report-Component ($versions.Count -gt 0) "$runtime 10 x64 (standard location)"
    }
}
$expected=ConvertFrom-Json @"
{
  "sing-box\\libcronet.dll": "3217C6260FBCA5F16072E0B79735742F40109A63BB0FF88FD6B96DD6B54A2928",
  "xray\\xray.exe": "15C2D007954AC53BA69B80EC91242786B3C0B71D52649165B4CA1D5CC96EF8F1",
  "sing-box\\sing-box.exe": "5C19BB3F8C12D4E85B3D47FE63123A7624B314B58DD7A8E32F51004F1C4D2FAF",
  "sing-box\\wintun.dll": "E5DA8447DC2C320EDC0FC52FA01885C103DE8C118481F683643CACC3220DAFCE",
  "xray\\wintun.dll": "E5DA8447DC2C320EDC0FC52FA01885C103DE8C118481F683643CACC3220DAFCE"
}
"@
foreach($item in $expected.PSObject.Properties){
    $path=Join-Path $Root ('Runtime\'+$item.Name)
    $valid=$false
    if(Test-Path -LiteralPath $path -PathType Leaf){
        $sha=[Security.Cryptography.SHA256]::Create()
        $stream=[IO.File]::OpenRead($path)
        try{$valid=([BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-','') -eq $item.Value)}
        finally{$stream.Dispose();$sha.Dispose()}
    }
    Report-Component $valid ("VPN SHA256 "+$item.Name)
}
foreach($file in 'ThatPet\thatpet.exe','ThatPet\WebView2Loader.dll','ThatPet\packs\Mesmerizer Miku\pack.json','ThatPet\packs\Kasane teto\pack.json','ThatPet\packs\Kasane Teto v2\pack.json'){
    Report-Component (Test-Path -LiteralPath (Join-Path $Root "App\$file") -PathType Leaf) $file -Optional
}
Report-Component (Test-Path "$programs\INCY\incy.exe") 'INCY (default location)' -Optional
Report-Component (Test-Path (Join-Path ([Environment]::GetFolderPath('DesktopDirectory')) 'zapret\service.bat')) 'Zapret (default location)' -Optional
Report-Component ((Test-Path "$Root\App\WebView2Loader.dll") -or (Test-Path "$Root\App\runtimes\win-x64\native\WebView2Loader.dll")) 'WebView2 loader'
Write-Output "Required checks failed: $script:errorsFound. External integrations and live connections not tested."
if($script:errorsFound){exit 1}