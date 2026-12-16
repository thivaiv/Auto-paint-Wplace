# tu dong kiem tra, tai .net 10 sdk/runtime con thieu (khong can quyen admin), build va khoi chay app

$ErrorActionPreference = 'Stop'
[Console]::InputEncoding = [System.Text.Encoding]::UTF8
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8

$checkOnly = $false
$noLaunch = $false
$selfTest = $false
$publishExe = $false

foreach ($arg in $args) {
    if ([string]::IsNullOrWhiteSpace($arg)) { continue }
    switch -Regex ($arg.Trim().ToLowerInvariant()) {
        '^(-checkonly|--check|-check)$' { $checkOnly = $true }
        '^(-nolaunch|--no-launch|-no-launch)$' { $noLaunch = $true }
        '^(-selftest|--selftest)$' { $selfTest = $true }
        '^(-publishexe|--publish-exe|-publish-exe)$' { $publishExe = $true }
        '^(-nopause|--no-pause|-no-pause)$' { }
        default {
            Write-Host "[!] Tham so khong hop le: $arg (ho tro: --check, --no-launch, --selftest, --publish-exe)" -ForegroundColor Yellow
            exit 2
        }
    }
}

$projectRoot = Split-Path -Parent $PSScriptRoot
$csprojPath = Join-Path $projectRoot 'WplacePainter.csproj'
if (-not (Test-Path -LiteralPath $csprojPath)) {
    Write-Host "[LOI] Khong tim thay file du an: $csprojPath" -ForegroundColor Red
    exit 1
}

function Inspect-DotNetExe {
    param([Parameter(Mandatory = $true)][string]$ExePath)

    $prevEap = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try {
        $sdkOut = & $ExePath --list-sdks 2>$null
        $sdkExit = $LASTEXITCODE
        $rtOut = & $ExePath --list-runtimes 2>$null
        $rtExit = $LASTEXITCODE
    }
    catch {
        return $null
    }
    finally {
        $ErrorActionPreference = $prevEap
    }

    if ($sdkExit -ne 0 -or $rtExit -ne 0) {
        return $null
    }

    $sdk10 = @($sdkOut | Where-Object { $_ -match '^10\.' })
    $desk10 = @($rtOut | Where-Object { $_ -match '^Microsoft\.WindowsDesktop\.App\s+10\.' })

    return [PSCustomObject]@{
        Exe          = $ExePath
        Root         = Split-Path -Parent $ExePath
        HasSdk10     = ($sdk10.Count -gt 0)
        HasDesktop10 = ($desk10.Count -gt 0)
        SdkList      = $sdk10
        DesktopList  = $desk10
    }
}

function Find-DotNet10 {
    param([string]$PreferredExe = '')

    $candidates = New-Object System.Collections.Generic.List[string]
    if (-not [string]::IsNullOrWhiteSpace($PreferredExe)) {
        $candidates.Add($PreferredExe)
    }

    $cmd = Get-Command dotnet -ErrorAction SilentlyContinue
    if ($cmd -and -not [string]::IsNullOrWhiteSpace($cmd.Source)) {
        $candidates.Add($cmd.Source)
    }

    if (-not [string]::IsNullOrWhiteSpace($env:ProgramFiles)) {
        $candidates.Add((Join-Path $env:ProgramFiles 'dotnet\dotnet.exe'))
    }
    if (-not [string]::IsNullOrWhiteSpace($env:LOCALAPPDATA)) {
        $candidates.Add((Join-Path $env:LOCALAPPDATA 'Microsoft\dotnet\dotnet.exe'))
    }
    if (-not [string]::IsNullOrWhiteSpace($env:USERPROFILE)) {
        $candidates.Add((Join-Path $env:USERPROFILE '.dotnet\dotnet.exe'))
    }

    $seen = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::OrdinalIgnoreCase)
    $partial = $null

    foreach ($raw in $candidates) {
        if ([string]::IsNullOrWhiteSpace($raw)) { continue }
        $full = [System.IO.Path]::GetFullPath($raw)
        if (-not $seen.Add($full)) { continue }
        if (-not (Test-Path -LiteralPath $full)) { continue }

        $info = Inspect-DotNetExe -ExePath $full
        if ($null -eq $info) { continue }

        if ($info.HasSdk10 -and $info.HasDesktop10) {
            return $info
        }
        if ($null -eq $partial -and ($info.HasSdk10 -or $info.HasDesktop10)) {
            $partial = $info
        }
    }

    return $partial
}

function Persist-UserDotNetEnv {
    param([Parameter(Mandatory = $true)][string]$InstallDir)

    # khong ghi de neu dotnet he thong trong program files da co .net 10
    $sysExe = if ($env:ProgramFiles) { Join-Path $env:ProgramFiles 'dotnet\dotnet.exe' } else { '' }
    if ($sysExe -and (Test-Path -LiteralPath $sysExe)) {
        $sysInfo = Inspect-DotNetExe -ExePath $sysExe
        if ($sysInfo -and $sysInfo.HasSdk10 -and $sysInfo.HasDesktop10) {
            return
        }
    }

    $curRoot = [Environment]::GetEnvironmentVariable('DOTNET_ROOT', 'User')
    if ([string]::IsNullOrWhiteSpace($curRoot)) {
        [Environment]::SetEnvironmentVariable('DOTNET_ROOT', $InstallDir, 'User')
    }

    $curPath = [Environment]::GetEnvironmentVariable('PATH', 'User')
    $parts = @()
    if (-not [string]::IsNullOrWhiteSpace($curPath)) {
        $parts = @($curPath -split ';' | Where-Object { -not [string]::IsNullOrWhiteSpace($_) })
    }

    $normInstall = $InstallDir.TrimEnd('\')
    $alreadyInPath = $false
    foreach ($p in $parts) {
        if ($p.TrimEnd('\').Equals($normInstall, [System.StringComparison]::OrdinalIgnoreCase)) {
            $alreadyInPath = $true
            break
        }
    }

    if (-not $alreadyInPath) {
        $newPath = if ($parts.Count -gt 0) { "$InstallDir;" + ($parts -join ';') } else { $InstallDir }
        [Environment]::SetEnvironmentVariable('PATH', $newPath, 'User')
    }
}

function Refresh-ProcessPath {
    $machinePath = [Environment]::GetEnvironmentVariable('PATH', 'Machine')
    $userPath = [Environment]::GetEnvironmentVariable('PATH', 'User')
    $combined = @($machinePath, $userPath) | Where-Object { -not [string]::IsNullOrWhiteSpace($_) }
    if ($combined.Count -gt 0) {
        $env:PATH = ($combined -join ';')
    }
}

function Install-DotNet10 {
    [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12

    $installDir = Join-Path $env:LOCALAPPDATA 'Microsoft\dotnet'
    $tempScript = Join-Path $env:TEMP ("wplace-dotnet-install-{0}.ps1" -f ([Guid]::NewGuid().ToString('N')))
    $urls = @(
        'https://dot.net/v1/dotnet-install.ps1',
        'https://builds.dotnet.microsoft.com/dotnet/scripts/v1/dotnet-install.ps1'
    )

    $installedOk = $false
    try {
        New-Item -ItemType Directory -Path $installDir -Force | Out-Null
        $downloaded = $false
        foreach ($url in $urls) {
            try {
                Write-Host "[*] Dang tai trinh cai dat .NET 10 chinh thuc tu Microsoft..." -ForegroundColor Cyan
                Invoke-WebRequest -Uri $url -OutFile $tempScript -UseBasicParsing -TimeoutSec 45
                if ((Test-Path -LiteralPath $tempScript) -and ((Get-Item -LiteralPath $tempScript).Length -gt 1024)) {
                    $downloaded = $true
                    break
                }
            }
            catch {
                Write-Host "[!] Khong tai duoc tu $url : $($_.Exception.Message)" -ForegroundColor Yellow
            }
        }

        if ($downloaded) {
            $prevEap = $ErrorActionPreference
            $ErrorActionPreference = 'Continue'
            try {
                Write-Host "[*] Dang cai dat .NET 10 SDK (x64) vao $installDir (khong can Admin)..." -ForegroundColor Cyan
                & $tempScript -Channel 10.0 -Architecture x64 -InstallDir $installDir -NoPath
                $sdkInstallExit = $LASTEXITCODE
            }
            finally {
                $ErrorActionPreference = $prevEap
            }

            $localExe = Join-Path $installDir 'dotnet.exe'
            $probe = Find-DotNet10 -PreferredExe $localExe

            if ($probe -and $probe.HasSdk10 -and -not $probe.HasDesktop10) {
                $prevEap = $ErrorActionPreference
                $ErrorActionPreference = 'Continue'
                try {
                    Write-Host "[*] Dang cai bo sung Microsoft.WindowsDesktop.App 10..." -ForegroundColor Cyan
                    & $tempScript -Channel 10.0 -Runtime windowsdesktop -Architecture x64 -InstallDir $installDir -NoPath
                }
                finally {
                    $ErrorActionPreference = $prevEap
                }
                $probe = Find-DotNet10 -PreferredExe $localExe
            }

            if ($sdkInstallExit -eq 0 -and $probe -and $probe.HasSdk10 -and $probe.HasDesktop10) {
                Persist-UserDotNetEnv -InstallDir $installDir
                $installedOk = $true
                return $probe
            }
        }
    }
    finally {
        if (Test-Path -LiteralPath $tempScript) {
            Remove-Item -LiteralPath $tempScript -Force -ErrorAction SilentlyContinue
        }
    }

    if (-not $installedOk) {
        $wingetCmd = Get-Command winget -ErrorAction SilentlyContinue
        if ($wingetCmd) {
            Write-Host "[*] Dang thu du phong bang winget (Microsoft.DotNet.SDK.10)..." -ForegroundColor Cyan
            $prevEap = $ErrorActionPreference
            $ErrorActionPreference = 'Continue'
            try {
                & $wingetCmd.Source install --id Microsoft.DotNet.SDK.10 --architecture x64 --accept-package-agreements --accept-source-agreements
                $wingetExit = $LASTEXITCODE
            }
            finally {
                $ErrorActionPreference = $prevEap
            }

            if ($wingetExit -eq 0) {
                Refresh-ProcessPath
                $probe = Find-DotNet10
                if ($probe -and $probe.HasSdk10 -and $probe.HasDesktop10) {
                    return $probe
                }
            }
        }
    }

    return $null
}

Write-Host "=== Wplace Painter Bootstrap ===" -ForegroundColor Cyan
$dotnet = Find-DotNet10

if (-not $dotnet -or -not ($dotnet.HasSdk10 -and $dotnet.HasDesktop10)) {
    Write-Host "[!] May chua du .NET 10 SDK + Windows Desktop Runtime 10 -> bat dau tu dong tai & cai dat..." -ForegroundColor Yellow
    $dotnet = Install-DotNet10
}

if (-not $dotnet -or -not ($dotnet.HasSdk10 -and $dotnet.HasDesktop10)) {
    Write-Host ""
    Write-Host "[LOI] Khong the tu dong cai dat .NET 10 SDK & Windows Desktop Runtime." -ForegroundColor Red
    Write-Host "Hay kiem tra ket noi mang hoac tai thu cong tai: https://dotnet.microsoft.com/download/dotnet/10.0" -ForegroundColor Yellow
    exit 1
}

# nap dotnet_root va path vao tien trinh hien tai de cac lenh con dung ngay lap tuc
$env:DOTNET_ROOT = $dotnet.Root
if (-not (($env:PATH -split ';') -contains $dotnet.Root)) {
    $env:PATH = "$($dotnet.Root);$env:PATH"
}

$sdkShow = if ($dotnet.SdkList.Count -gt 0) { $dotnet.SdkList[-1] } else { '10.x' }
$deskShow = if ($dotnet.DesktopList.Count -gt 0) { $dotnet.DesktopList[-1] } else { '10.x' }
Write-Host "[OK] Dotnet: $($dotnet.Exe)" -ForegroundColor Green
Write-Host "[OK] SDK: $sdkShow" -ForegroundColor Green
Write-Host "[OK] Desktop Runtime: $deskShow" -ForegroundColor Green

if ($checkOnly) {
    exit 0
}

# dong ban cu neu dang mo de tranh loi khoa file exe khi build
$running = Get-Process -Name 'WplacePainter' -ErrorAction SilentlyContinue
if ($running) {
    Write-Host "[*] Dang dong WplacePainter cu truoc khi build lai..." -ForegroundColor Yellow
    $running | Stop-Process -Force -ErrorAction SilentlyContinue
    Start-Sleep -Milliseconds 300
}

if ($publishExe) {
    $publishDir = Join-Path $projectRoot 'publish'
    if (Test-Path -LiteralPath $publishDir) {
        Remove-Item -LiteralPath $publishDir -Recurse -Force
    }
    New-Item -ItemType Directory -Path $publishDir -Force | Out-Null

    Write-Host "[*] Dang dong goi 1 file EXE doc lap (win-x64 self-contained)..." -ForegroundColor Cyan
    $prevEap = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try {
        & $dotnet.Exe publish $csprojPath -c Release -r win-x64 --self-contained true `
            -p:PublishSingleFile=true `
            -p:IncludeNativeLibrariesForSelfExtract=true `
            -p:EnableCompressionInSingleFile=true `
            -p:DebugType=none `
            -p:DebugSymbols=false `
            -o $publishDir --nologo
        $pubExit = $LASTEXITCODE
    }
    finally {
        $ErrorActionPreference = $prevEap
    }

    if ($pubExit -ne 0) {
        Write-Host "[LOI] Dong goi that bai (exit code $pubExit)." -ForegroundColor Red
        exit $pubExit
    }

    $pubExe = Join-Path $publishDir 'WplacePainter.exe'
    if (-not (Test-Path -LiteralPath $pubExe)) {
        Write-Host "[LOI] Khong tim thay file EXE sau khi dong goi: $pubExe" -ForegroundColor Red
        exit 1
    }

    $sizeMb = [Math]::Round(((Get-Item -LiteralPath $pubExe).Length / 1MB), 2)
    Write-Host "[OK] Da dong goi xong: $pubExe ($sizeMb MB)" -ForegroundColor Green
    exit 0
}

Write-Host "[*] Dang restore & build ban Release..." -ForegroundColor Cyan
$prevEap = $ErrorActionPreference
$ErrorActionPreference = 'Continue'
try {
    & $dotnet.Exe build $csprojPath -c Release --nologo -v minimal
    $buildExit = $LASTEXITCODE
}
finally {
    $ErrorActionPreference = $prevEap
}

if ($buildExit -ne 0) {
    Write-Host "[LOI] Build that bai (exit code $buildExit)." -ForegroundColor Red
    exit $buildExit
}

$exePath = Join-Path $projectRoot 'bin\Release\net10.0-windows\WplacePainter.exe'
if (-not (Test-Path -LiteralPath $exePath)) {
    Write-Host "[LOI] Khong tim thay file sau khi build: $exePath" -ForegroundColor Red
    exit 1
}

if ($selfTest) {
    Write-Host "[*] Dang chay bo kiem thu --selftest..." -ForegroundColor Cyan
    $prevEap = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try {
        & $dotnet.Exe run --project $csprojPath -c Release --no-build -- --selftest
        $testExit = $LASTEXITCODE
    }
    finally {
        $ErrorActionPreference = $prevEap
    }
    exit $testExit
}

if ($noLaunch) {
    Write-Host "[OK] Da san sang: $exePath" -ForegroundColor Green
    exit 0
}

Write-Host "[*] Dang khoi chay WplacePainter..." -ForegroundColor Green
Start-Process -FilePath $exePath -WorkingDirectory $projectRoot
exit 0
