$ErrorActionPreference='Stop'
$rootDirectory=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$version=(Get-Content -LiteralPath (Join-Path $PSScriptRoot 'version.txt') -Raw).Trim()
if($version -notmatch '^\d+\.\d+\.\d+$'){throw 'Invalid Paperlight version'}
$versionSource=[IO.Path]::GetTempFileName()
try {
    @"
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]
[assembly: System.Reflection.AssemblyVersion("$version.0")]
[assembly: System.Reflection.AssemblyFileVersion("$version.0")]
[assembly: System.Reflection.AssemblyInformationalVersion("$version")]
"@ | Set-Content -LiteralPath $versionSource -Encoding ASCII
    $sources='Updater.cs','PdfPrinting.cs','PrintPreview.cs','AboutDialog.cs','Theme.cs','Pdf.cs','Model.cs','Editor.cs','Signatures.cs','SignatureImport.cs','Program.cs','FileAssociation.cs'
    $paths=$sources | ForEach-Object { Join-Path $PSScriptRoot $_ }
    & $compiler /nologo /target:winexe /platform:x64 /optimize+ "/out:$rootDirectory\Paperlight.exe" "/win32icon:$rootDirectory\Paperlight.ico" /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.Web.Extensions.dll /reference:System.IO.Compression.dll $versionSource $paths
    if($LASTEXITCODE -ne 0){throw 'Build failed'}
} finally {
    Remove-Item -LiteralPath $versionSource -Force
}
