<#
.SYNOPSIS
    Runs the Rhino Power Toys test suites.

.DESCRIPTION
    Three suites, in the order they should fail in:

      unit        xUnit over the plain C# (module host, parsers, rankers), no Rhino needed
      smoke       the plugin loads at startup, registers, and its dashboard opens
      regression  modules switched, failing and undoing under real Rhino events

    The unit suite runs with dotnet test. The other two run inside Rhino, which
    opens a copy of a template and runs tests/rhino/run_in_rhino.py. That script
    writes tests/artifacts/rhino-report-<runtime>.json. Rhino's own exit code
    says nothing about the results, so this script reads that report.

    Rhino 8 can host .NET 8 and .NET 10. The in-Rhino suites run once per
    runtime, chosen per launch with Rhino's /netcore-8 and /netcore-10 switches,
    so the runtime set in Rhino's own options is left alone. The launched Rhino
    gets _RHINO_POWERTOYS_TEST_MODULES=1, which registers the hidden test
    modules; no other Rhino sees it.

.PARAMETER Suite
    all (default), unit, rhino, smoke or regression. "rhino" means smoke and
    regression. Comma separated values are accepted, for example "unit,smoke".

.PARAMETER Runtime
    both (default), net8, net10 or default (whatever Rhino is set to).

.PARAMETER SkipBuild
    Skips rebuilding the plugin before the in-Rhino suites.

.PARAMETER ModuleDirs
    Folders of other plugins the launched Rhino loads beside Power Toys, separated by
    semicolons, for the plugin module cases. By default: the contract 2 fixture plugin
    built from tests/fixtures/MarkerV2, and 44 View's build output when the
    rhino3d-44-view repository sits next to this one.

.PARAMETER Template
    The .3dm to start from. Rhino opens a copy of it in tests/artifacts, so the
    template itself is never opened or locked.

.EXAMPLE
    powershell -File tests\run-tests.ps1
    powershell -File tests\run-tests.ps1 -Suite unit
    powershell -File tests\run-tests.ps1 -Suite regression -Runtime net8 -SkipBuild
#>
[CmdletBinding()]
param(
    [string] $Suite = "all",
    [string] $Runtime = "both",
    [switch] $SkipBuild,
    [string] $ModuleDirs = "",
    [string] $Template = "$env:APPDATA\McNeel\Rhinoceros\8.0\Localization\en-US\Template Files\Small Objects - Millimeters.3dm",
    [string] $RhinoExe = "C:\Program Files\Rhino 8\System\Rhino.exe",
    [int]    $TimeoutSeconds = 600
)

$ErrorActionPreference = "Stop"

$testsDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$root = Split-Path -Parent $testsDir
$artifacts = Join-Path $testsDir "artifacts"
$project = Join-Path $root "src\RhinoPowerToys\RhinoPowerToys.csproj"
$unitProject = Join-Path $testsDir "RhinoPowerToys.Core.Tests\RhinoPowerToys.Core.Tests.csproj"
$binDir = Join-Path $root "src\RhinoPowerToys\bin\Release\net8.0"

$requested = @()
foreach ($name in $Suite.Split(",")) { $requested += $name.Trim().ToLower() }

function Wants([string] $name) {
    if ($requested -contains "all") { return $true }
    if ($requested -contains $name) { return $true }
    if ($requested -contains "rhino" -and ($name -eq "smoke" -or $name -eq "regression")) { return $true }
    return $false
}

$runtimeSwitches = [ordered]@{ "net8" = "/netcore-8"; "net10" = "/netcore-10"; "default" = "" }
switch ($Runtime.ToLower()) {
    "both"    { $runtimes = @("net8", "net10") }
    "net8"    { $runtimes = @("net8") }
    "net10"   { $runtimes = @("net10") }
    "default" { $runtimes = @("default") }
    default {
        Write-Host "Unknown -Runtime '$Runtime'. Use both, net8, net10 or default." -ForegroundColor Red
        exit 1
    }
}

if (-not (Test-Path $artifacts)) { New-Item -ItemType Directory -Path $artifacts | Out-Null }

$unitOk = $true
$rhinoOk = $true
$ranAnything = $false

# ---- unit -------------------------------------------------------------------

if (Wants "unit") {
    $ranAnything = $true
    Write-Host ""
    Write-Host "== unit suite (dotnet test) ==" -ForegroundColor Cyan
    dotnet test $unitProject --nologo -v q
    if ($LASTEXITCODE -ne 0) { $unitOk = $false }
}

# ---- in-Rhino suites --------------------------------------------------------

$rhinoSuites = @()
foreach ($name in @("smoke", "regression")) {
    if (Wants $name) { $rhinoSuites += $name }
}

if ($rhinoSuites.Count -gt 0) {
    $ranAnything = $true

    if (-not (Test-Path $RhinoExe)) {
        Write-Host "Rhino was not found at $RhinoExe" -ForegroundColor Red
        exit 1
    }
    if (-not (Test-Path $Template)) {
        Write-Host "Template document not found: $Template" -ForegroundColor Red
        Write-Host "Pass -Template with the path of any Rhino template." -ForegroundColor Red
        exit 1
    }

    $fixtureProject = Join-Path $testsDir "fixtures\MarkerV2\MarkerV2.csproj"
    if (-not $SkipBuild) {
        Write-Host ""
        Write-Host "== building the plugin (Release) ==" -ForegroundColor Cyan
        dotnet build $project -c Release --nologo -v q
        if ($LASTEXITCODE -ne 0) {
            Write-Host "The plugin did not build; the in-Rhino suites cannot run." -ForegroundColor Red
            exit 1
        }
        dotnet build $fixtureProject -c Release --nologo -v q
    }

    if ($ModuleDirs -eq "") {
        $dirs = @(Join-Path $testsDir "fixtures\MarkerV2\bin\Release\net8.0")
        $sibling = Join-Path (Split-Path -Parent $root) "rhino3d-44-view\src\FourFourView\bin\Release\net8.0"
        if (Test-Path (Join-Path $sibling "FourFourView.rhp")) { $dirs += $sibling }
        $ModuleDirs = ($dirs | ForEach-Object { $_ + "\" }) -join ";"
    }

    # Results from an earlier run must not be mistaken for this one's.
    Get-ChildItem -Path $artifacts -File |
        Where-Object { @(".png", ".json", ".log", ".3dm", ".3dmbak", ".rhl") -contains $_.Extension } |
        Remove-Item -Force -ErrorAction SilentlyContinue

    foreach ($rt in $runtimes) {
        Write-Host ""
        Write-Host ("== in-Rhino suites on " + $rt + ": " + ($rhinoSuites -join ", ") + " ==") -ForegroundColor Cyan

        $report = Join-Path $artifacts "rhino-report-$rt.json"
        $log = Join-Path $artifacts "rhino-tests-$rt.log"
        $model = Join-Path $artifacts "test-model-$rt.3dm"
        Copy-Item -LiteralPath $Template -Destination $model -Force

        # RHINO_PACKAGE_DIRS makes Rhino load the freshly built plugin with no install step.
        $env:RHINO_PACKAGE_DIRS = $binDir + "\" + $(if ($ModuleDirs) { ";" + $ModuleDirs } else { "" })
        $env:_RHINO_POWERTOYS_TEST_MODULES = "1"
        $env:_RPT_TESTS_DIR = $testsDir
        $env:_RPT_RHP = Join-Path $binDir "RhinoPowerToys.rhp"
        $env:_RPT_SUITES = ($rhinoSuites -join ",")
        $env:_RPT_RUNTIME = $rt

        $entry = Join-Path $testsDir "rhino\run_in_rhino.py"
        $rhinoArgs = "`"$model`" /nosplash " + $runtimeSwitches[$rt] + " /runscript=`"-_RunPythonScript $entry`""
        $process = Start-Process -FilePath $RhinoExe -ArgumentList $rhinoArgs -PassThru
        Write-Host ("Rhino started (pid " + $process.Id + "); waiting up to $TimeoutSeconds s")

        # Wait for Rhino to close. Once the report is written the suites are over, so a
        # Rhino still open a minute later is stuck at exit and is stopped.
        $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
        $reportSeen = $null
        while (-not $process.HasExited) {
            if ((Get-Date) -gt $deadline) { break }
            if ($null -eq $reportSeen -and (Test-Path $report)) { $reportSeen = Get-Date }
            if ($null -ne $reportSeen -and ((Get-Date) - $reportSeen).TotalSeconds -gt 60) { break }
            Start-Sleep -Milliseconds 500
        }
        if (-not $process.HasExited) {
            Write-Host "Rhino did not close on its own; stopping it." -ForegroundColor Yellow
            Stop-Process -Id $process.Id -Force -Confirm:$false
        }

        Remove-Item Env:_RHINO_POWERTOYS_TEST_MODULES -ErrorAction SilentlyContinue

        if (Test-Path $log) { Get-Content $log }

        if (-not (Test-Path $report)) {
            Write-Host ""
            Write-Host "No report was written on $rt. Rhino never reached the end of the suites." -ForegroundColor Red
            $rhinoOk = $false
        }
        else {
            $data = Get-Content $report -Raw | ConvertFrom-Json
            Write-Host ""
            Write-Host ("in-Rhino on " + $rt + ": " + $data.counts.passed + " passed, " +
                        $data.counts.failed + " failed, " + $data.counts.error + " errored")
            if (-not $data.ok) { $rhinoOk = $false }
        }
    }
}

# ---- summary ----------------------------------------------------------------

Write-Host ""
if (-not $ranAnything) {
    Write-Host "No suite matched -Suite '$Suite'. Use all, unit, rhino, smoke or regression." -ForegroundColor Yellow
    exit 1
}
if ($unitOk -and $rhinoOk) {
    Write-Host "All requested suites passed." -ForegroundColor Green
    exit 0
}
Write-Host "Some suites failed." -ForegroundColor Red
exit 1
