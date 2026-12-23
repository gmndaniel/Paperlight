# Paperlight

A lightweight, offline PDF editor for Windows x64. Add English and Hebrew text, shapes, images and saved signatures. Select and copy original PDF text, zoom with Ctrl + scroll, and merge, split, delete or rotate pages.

## Use Paperlight

- [Open Paperlight in your browser](https://gmndaniel.github.io/Paperlight/)
- [Download the Windows desktop app](https://github.com/gmndaniel/Paperlight/releases/latest)

The browser edition opens and edits PDFs on your device. Saved signatures stay in that browser. **Save** writes to the open file when your browser grants write access. **Save as…** chooses a new file or lets you name a downloaded copy. For PDFs opened without write access, you can download a copy or use your device’s share menu. **Print** opens your browser’s print dialog.

The static web edition is in `docs/` and is published by GitHub Pages. To preview it locally, run `python -m http.server --directory docs 8080` and open `http://localhost:8080/`.

## Build and run on Windows

1. On Windows x64 with .NET Framework 4.8, run `powershell -ExecutionPolicy Bypass -File .\source\build.ps1` from the repository root.
2. Download the pinned [PDFium Windows x64 archive](https://github.com/bblanchon/pdfium-binaries/releases/download/chromium/8193/pdfium-win-x64.tgz) and extract `bin/pdfium.dll` next to `Paperlight.exe`.
3. Run `Paperlight.exe`. Use `Paperlight.exe --set-default` if you want to select Paperlight in Windows default app settings.

PDFium archive SHA-256 is `7AF887B8D1644395B5B2F536C67E58C8901E6CD5D3AE78B6D1AA94E6CB92017F`.

## Signatures

Choose **Signature → Import** to add a saved signature. Turn on **Remove white background** to preview transparency before saving. Turning it off restores the original preview.

## Printing

Choose **Print** or press **Ctrl+P** to open one window with printer settings and a live preview. Select the printer, paper size, orientation, color mode, copies, margins, and pages. The preview includes annotations and rotations. Two-sided printing and paper source options depend on the printer. Paperlight respects PDF print permissions.

## Updates

Choose **About → Update** to check GitHub for a newer stable Windows release. Paperlight verifies the downloaded ZIP against GitHub’s SHA-256 digest before installing it. Save or discard any open edits when prompted.

Set `source/version.txt` to the release version before building. For a tag such as `v3.2.1`, upload `Paperlight-3.2.1-Windows-x64.zip` with a `Paperlight/` folder containing the executable, configuration, icon, PDFium DLL, README, and license notices. The tag and executable version must match.

## Saving PDFs

Save writes to the current PDF. Save As opens the Windows file picker to choose a new file. Saved additions are flattened into the PDF, and original PDF text stays selectable. Use the Rotate Left and Rotate Right buttons next to Pages to turn the current page, or drag the dot on a selected shape or image to turn that object. Protected PDFs that open without a password are read-only in Paperlight and support on-screen rotation. Editing, copying, and saving are disabled for these files. Password-required PDFs need an unlocked copy. XFA forms are unsupported.

## License

Paperlight source and original assets are licensed under [MIT](LICENSE). PDFium and its bundled libraries have [separate license notices](licenses/). Include that directory in any release ZIP that bundles PDFium.

## Maintainer

Daniel Gomon · [GitHub](https://github.com/gmndaniel) · [LinkedIn](https://www.linkedin.com/in/gmndaniel/)

PDFium is based in part on the work of the FreeType Project.
This software is based in part on the work of the Independent JPEG Group.
