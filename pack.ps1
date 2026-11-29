# Builds dist/Wavekeeper-<version>.zip (Thunderstore / manual install) from package/.
# Run after build.sh:  powershell -File pack.ps1
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$version = (Get-Content "$root\package\manifest.json" -Raw | ConvertFrom-Json).version_number

New-Item -ItemType Directory -Force "$root\package\plugins\Wavekeeper" | Out-Null
Copy-Item "$root\bin\Wavekeeper.dll" "$root\package\plugins\Wavekeeper\Wavekeeper.dll" -Force
# the board's model and the rider's poses (from the Board Bench editor) sit next to the dll
foreach ($j in "board.json", "rider.json", "rest.json") { Copy-Item "$root\data\$j" "$root\package\plugins\Wavekeeper\$j" -Force }
New-Item -ItemType Directory -Force "$root\dist" | Out-Null
$zip = "$root\dist\Wavekeeper-$version.zip"
if (Test-Path $zip) { Remove-Item $zip -Confirm:$false }

# Build the zip by hand so entries use "/" (Compress-Archive on Windows PowerShell writes "\").
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
$z = [IO.Compression.ZipFile]::Open($zip, 'Create')
foreach ($f in Get-ChildItem "$root\package" -Recurse -File) {
  $rel = $f.FullName.Substring("$root\package\".Length).Replace('\', '/')
  [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($z, $f.FullName, $rel)
}
$z.Dispose()
Write-Host "Criado / created: $zip"
