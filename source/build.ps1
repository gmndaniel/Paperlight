$ErrorActionPreference='Stop'
$rootDirectory=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
& $compiler /nologo /target:winexe /platform:x64 /optimize+ "/out:$rootDirectory\Paperlight.exe" "/win32icon:$rootDirectory\Paperlight.ico" /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.Web.Extensions.dll "$PSScriptRoot\PdfPrinting.cs" "$PSScriptRoot\PrintPreview.cs" "$PSScriptRoot\AboutDialog.cs" "$PSScriptRoot\Theme.cs" "$PSScriptRoot\Pdf.cs" "$PSScriptRoot\Model.cs" "$PSScriptRoot\Editor.cs" "$PSScriptRoot\Signatures.cs" "$PSScriptRoot\Program.cs" "$PSScriptRoot\FileAssociation.cs"
if($LASTEXITCODE -ne 0){throw 'Build failed'}
