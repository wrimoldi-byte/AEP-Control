$ErrorActionPreference = 'Stop'
$publish = Join-Path $PWD 'publish'
$package = Join-Path $env:USERPROFILE '.nuget\packages\tesseract\5.2.0'
$native = Join-Path $publish 'x64'
$data = Join-Path $publish 'tessdata'
New-Item -ItemType Directory -Force $native, $data | Out-Null
foreach ($name in @('tesseract50.dll','leptonica-1.82.0.dll')) {
    $dll = Get-ChildItem -Path $package -Recurse -File -Filter $name | Where-Object { $_.FullName -match '[\\/]x64[\\/]' } | Select-Object -First 1
    if (-not $dll) { throw "Native dependency not found: $name" }
    Copy-Item $dll.FullName (Join-Path $native $name) -Force
}
# App-local runtime libraries from the installed Windows build environment when available.
foreach ($name in @('vcruntime140.dll','vcruntime140_1.dll','msvcp140.dll','msvcp140_1.dll','msvcp140_2.dll')) {
    $dll = Join-Path $env:windir "System32\$name"
    if (Test-Path $dll) { Copy-Item $dll (Join-Path $publish $name) -Force }
}
Invoke-WebRequest -Uri 'https://raw.githubusercontent.com/tesseract-ocr/tessdata_fast/4.1.0/eng.traineddata' -OutFile (Join-Path $data 'eng.traineddata')
Invoke-WebRequest -Uri 'https://raw.githubusercontent.com/tesseract-ocr/tessdata_fast/4.1.0/LICENSE' -OutFile (Join-Path $data 'LICENSE.txt')
@'
Tesseract 5.2.0 .NET wrapper and English OCR data: Apache-2.0
https://github.com/charlesw/tesseract
https://github.com/tesseract-ocr/tesseract
https://github.com/tesseract-ocr/tessdata_fast
Leptonica: BSD-2-Clause
https://github.com/DanBloomberg/leptonica
'@ | Set-Content (Join-Path $publish 'OCR-NOTICES.txt')
$p = Start-Process -FilePath (Join-Path $publish 'AEPControl.exe') -ArgumentList '--ocr-self-test' -WorkingDirectory $publish -Wait -PassThru
if ($p.ExitCode -ne 0) { throw "Published Tesseract smoke test failed (exit $($p.ExitCode))" }
