# Paperlight

A lightweight, offline PDF editor for Windows x64. Add English and Hebrew text, shapes, images and saved signatures. Select and copy original PDF text, zoom with Ctrl + scroll, and merge, split, delete or rotate pages.

## Build and run

1. On Windows x64 with .NET Framework 4.8, run `powershell -ExecutionPolicy Bypass -File .\source\build.ps1` from the repository root.
2. Download the pinned [PDFium Windows x64 archive](https://github.com/bblanchon/pdfium-binaries/releases/download/chromium/8193/pdfium-win-x64.tgz) and extract `bin/pdfium.dll` next to `Paperlight.exe`.
3. Run `Paperlight.exe`. Use `Paperlight.exe --set-default` if you want to select Paperlight in Windows default app settings.

PDFium archive SHA-256 is `7AF887B8D1644395B5B2F536C67E58C8901E6CD5D3AE78B6D1AA94E6CB92017F`.

## Printing

Choose **Print** or press **Ctrl+P** to open one window with printer settings and a live preview. Select the printer, paper size, orientation, color mode, copies, margins, and pages. The preview includes annotations and rotations. Two-sided printing and paper source options depend on the printer. Paperlight respects PDF print permissions.

## Saving PDFs

Save As opens the Windows file picker first. Saved additions are flattened into the PDF, and original PDF text stays selectable. Use the Rotate Left and Rotate Right buttons next to Pages to turn the current page. Protected PDFs that open without a password are read-only in Paperlight and support on-screen rotation. Editing, copying, and saving are disabled for these files. Password-required PDFs need an unlocked copy. XFA forms are unsupported.

## License

Paperlight source and original assets are licensed under [MIT](LICENSE). PDFium and its bundled libraries have [separate license notices](licenses/). Include that directory in any release ZIP that bundles PDFium.

## Maintainer

Daniel Gomon · [GitHub](https://github.com/gmndaniel) · [LinkedIn](https://www.linkedin.com/in/gmndaniel/)

PDFium is based in part on the work of the FreeType Project.
This software is based in part on the work of the Independent JPEG Group.
