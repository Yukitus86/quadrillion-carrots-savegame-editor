# Builds both editions into a versioned release folder:
#   release\v<version>\Windows\QuadrillionCarrotsEditor.exe                  (WPF, self-contained single file)
#   release\v<version>\Windows\QuadrillionCarrotsEditor-v<version>-Windows.zip
#   release\v<version>\Linux\QuadrillionCarrotsEditor                        (Avalonia, self-contained single file)
#   release\v<version>\Linux\QuadrillionCarrotsEditor-v<version>-Linux-x64.tar.gz
param([string]$Version = "1.2")
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

$out = Join-Path $PSScriptRoot "release\v$Version"
$win = Join-Path $out 'Windows'
$lin = Join-Path $out 'Linux'
if (Test-Path $out) { Remove-Item $out -Recurse -Force }
New-Item -ItemType Directory -Force $win, $lin | Out-Null

dotnet publish src\QuadrillionCarrotsEditor\QuadrillionCarrotsEditor.csproj -c Release -o $win -nologo
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

dotnet publish src\QuadrillionCarrotsEditor.Linux\QuadrillionCarrotsEditor.Linux.csproj -c Release -r linux-x64 -o $lin -nologo
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

# keep only the single-file binaries
Get-ChildItem $win | Where-Object { $_.Name -ne 'QuadrillionCarrotsEditor.exe' } | Remove-Item -Recurse -Force
Get-ChildItem $lin | Where-Object { $_.Name -ne 'QuadrillionCarrotsEditor' } | Remove-Item -Recurse -Force

Compress-Archive -Path (Join-Path $win 'QuadrillionCarrotsEditor.exe') -DestinationPath (Join-Path $win "QuadrillionCarrotsEditor-v$Version-Windows.zip") -Force

# tar.gz keeps the executable bit for Linux users (py launcher preferred: "python" may be the Store alias)
$py = if (Get-Command py -ErrorAction SilentlyContinue) { "py" } else { "python" }
$tgz = Join-Path $lin "QuadrillionCarrotsEditor-v$Version-Linux-x64.tar.gz"
& $py -I -c "import tarfile,sys; t=tarfile.open(sys.argv[1],'w:gz'); ti=t.gettarinfo(sys.argv[2],'QuadrillionCarrotsEditor'); ti.mode=0o755; ti.uid=ti.gid=0; ti.uname=ti.gname=''; t.addfile(ti, open(sys.argv[2],'rb')); t.close()" $tgz (Join-Path $lin 'QuadrillionCarrotsEditor')
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Get-ChildItem $win, $lin | ForEach-Object { "{0,-60} {1,8:N1} MB" -f $_.FullName.Substring($PSScriptRoot.Length + 1), ($_.Length / 1MB) }
