param(
    [string]$GameDir = ""
)

$ErrorActionPreference = "Stop"

$srcDir = Split-Path -Parent $MyInvocation.MyCommand.Path

if ([string]::IsNullOrWhiteSpace($GameDir)) {
    $candidates = @(
        "C:\Program Files (x86)\Steam\steamapps\common\Probably Stolen",
        "C:\Program Files\Steam\steamapps\common\Probably Stolen",
        "D:\Steam\steamapps\common\Probably Stolen",
        "D:\SteamLibrary\steamapps\common\Probably Stolen",
        "E:\Steam\steamapps\common\Probably Stolen",
        "E:\SteamLibrary\steamapps\common\Probably Stolen",
        "F:\Steam\steamapps\common\Probably Stolen",
        "F:\SteamLibrary\steamapps\common\Probably Stolen"
    )
    foreach ($vdf in @("C:\Program Files (x86)\Steam\steamapps\libraryfolders.vdf", "C:\Program Files\Steam\steamapps\libraryfolders.vdf", "D:\Steam\steamapps\libraryfolders.vdf")) {
        if (Test-Path $vdf) {
            $content = Get-Content $vdf -Raw -ErrorAction SilentlyContinue
            foreach ($m in [regex]::Matches($content, '"path"\s+"([^"]+)"')) {
                $lib = ($m.Groups[1].Value -replace '\\\\', '\')
                $cand = Join-Path $lib "steamapps\common\Probably Stolen"
                if ($candidates -notcontains $cand) { $candidates += $cand }
            }
        }
    }
    foreach ($c in $candidates) {
        if (Test-Path (Join-Path $c "Probably Stolen_Data\Managed\Assembly-CSharp.dll")) {
            $GameDir = $c
            break
        }
    }
}

if ([string]::IsNullOrWhiteSpace($GameDir) -or -not (Test-Path (Join-Path $GameDir "Probably Stolen_Data\Managed\Assembly-CSharp.dll"))) {
    throw "Could not auto-locate 'Probably Stolen' with Managed DLLs. Please pass -GameDir '<path to Probably Stolen>'."
}

$managedDir = Join-Path $GameDir "Probably Stolen_Data\Managed"
$deployDir = Join-Path $GameDir "Mods\DeepSpaceQoLSuite"

$csc = Get-ChildItem "C:\Program Files\Microsoft Visual Studio" -Recurse -Filter "csc.exe" -ErrorAction SilentlyContinue |
    Where-Object { $_.FullName -like "*Roslyn\csc.exe" } |
    Select-Object -First 1 -ExpandProperty FullName

if (-not $csc -or -not (Test-Path $csc)) {
    $csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
}

Write-Host "GameDir : $GameDir"
Write-Host "Compiler: $csc"
New-Item -ItemType Directory -Force -Path $deployDir | Out-Null

$outDll = Join-Path $deployDir "DeepSpaceQoLSuite.dll"

$refs = @(
    "Assembly-CSharp.dll",
    "mscorlib.dll",
    "netstandard.dll",
    "System.dll",
    "System.Core.dll",
    "UnityEngine.dll",
    "UnityEngine.CoreModule.dll",
    "UnityEngine.AudioModule.dll",
    "UnityEngine.InputLegacyModule.dll",
    "UnityEngine.TextRenderingModule.dll",
    "UnityEngine.UI.dll",
    "Unity.TextMeshPro.dll"
)

$refArgs = @()
foreach ($r in $refs) {
    $p = Join-Path $managedDir $r
    if (Test-Path $p) {
        $refArgs += "/r:$p"
    } else {
        Write-Warning "Reference not found: $p"
    }
}

$csFiles = Get-ChildItem -Path $srcDir -Filter "*.cs" | Select-Object -ExpandProperty FullName

$argsList = @(
    "/nologo",
    "/target:library",
    "/optimize+",
    "/langversion:latest",
    "/nostdlib+",
    "/out:$outDll"
) + $refArgs + $csFiles

& $csc @argsList
if ($LASTEXITCODE -ne 0) {
    throw "Compilation failed with exit code $LASTEXITCODE"
}

Copy-Item (Join-Path $srcDir "manifest.xml") (Join-Path $deployDir "manifest.xml") -Force
$prevSrc = Join-Path $srcDir "preview.png"
if (Test-Path $prevSrc) {
    Copy-Item $prevSrc (Join-Path $deployDir "preview.png") -Force
}

$texSrc = Join-Path $srcDir "Textures"
$texDst = Join-Path $deployDir "Textures"
if (Test-Path $texSrc) {
    if (Test-Path $texDst) { Remove-Item $texDst -Recurse -Force }
    Copy-Item $texSrc $texDst -Recurse -Force
}

Write-Host "Build and deploy succeeded!"
Write-Host "Deployed to: $deployDir"
Get-ChildItem $deployDir -Recurse | Select-Object FullName, Length, LastWriteTime
