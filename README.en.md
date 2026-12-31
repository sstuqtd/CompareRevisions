# CompareRevisions

Browse SVN history, compare two committed revisions and export changed files. Choose a language at the top right or follow your system language. Switching languages keeps your selection and report. SVN messages, paths, authors and file contents retain their original text.

## Download v1.0.3

Extract the archive for your platform and install the SVN command-line client separately (1.14 recommended).

| Platform | Download |
| --- | --- |
| Windows x64 | [ZIP](https://github.com/sstuqtd/CompareRevisions/releases/download/v1.0.3/CompareRevisions-win-x64.zip) |
| macOS 14+ · Apple Silicon | [ZIP](https://github.com/sstuqtd/CompareRevisions/releases/download/v1.0.3/CompareRevisions-osx-arm64.zip) |
| macOS 14+ · Intel | [ZIP](https://github.com/sstuqtd/CompareRevisions/releases/download/v1.0.3/CompareRevisions-osx-x64.zip) |
| Linux x64 | [TAR.GZ](https://github.com/sstuqtd/CompareRevisions/releases/download/v1.0.3/CompareRevisions-linux-x64.tar.gz) |

[Release notes](https://github.com/sstuqtd/CompareRevisions/releases/tag/v1.0.3) · [SHA-256 checksums](https://github.com/sstuqtd/CompareRevisions/releases/download/v1.0.3/SHA256SUMS.txt)

<!-- languages -->
## Languages and quick starts

All Windows, macOS and Linux packages include **48 interface languages**. Choose a language in the top-right menu or follow the system language. The new translations are machine-assisted. Corrections are welcome.

**Want to change a label or add your language?** Choose **Settings → Open language folder**, edit or add a JSON file, then click **Reload translations**. No build or restart is needed.

[Edit an existing translation](#edit-an-existing-translation) · [Add a language](#add-a-language) · [Danish example](docs/examples/da-DK.json)

[English](#run) · [简体中文](README.md#快速开始)

[Русский](docs/i18n/ru-RU.md) · [한국어](docs/i18n/ko-KR.md) · [Français](docs/i18n/fr-FR.md) · [Deutsch](docs/i18n/de-DE.md) · [日本語](docs/i18n/ja-JP.md) · [Español](docs/i18n/es-ES.md) · [Português](docs/i18n/pt-BR.md) · [हिन्दी](docs/i18n/hi-IN.md) · [العربية](docs/i18n/ar-SA.md) · [Indonesia](docs/i18n/id-ID.md) · [বাংলা](docs/i18n/bn-BD.md) · [Tiếng Việt](docs/i18n/vi-VN.md) · [Türkçe](docs/i18n/tr-TR.md) · [Italiano](docs/i18n/it-IT.md) · [Українська](docs/i18n/uk-UA.md) · [Polski](docs/i18n/pl-PL.md) · [فارسی](docs/i18n/fa-IR.md) · [اردو](docs/i18n/ur-PK.md) · [ไทย](docs/i18n/th-TH.md) · [Nederlands](docs/i18n/nl-NL.md) · [ਪੰਜਾਬੀ](docs/i18n/pa-IN.md) · [Kiswahili](docs/i18n/sw-KE.md) · [తెలుగు](docs/i18n/te-IN.md) · [मराठी](docs/i18n/mr-IN.md) · [தமிழ்](docs/i18n/ta-IN.md) · [Filipino](docs/i18n/fil-PH.md) · [ગુજરાતી](docs/i18n/gu-IN.md) · [ಕನ್ನಡ](docs/i18n/kn-IN.md) · [മലയാളം](docs/i18n/ml-IN.md) · [Melayu](docs/i18n/ms-MY.md) · [Română](docs/i18n/ro-RO.md) · [Čeština](docs/i18n/cs-CZ.md) · [Magyar](docs/i18n/hu-HU.md) · [Ελληνικά](docs/i18n/el-GR.md) · [Svenska](docs/i18n/sv-SE.md) · [עברית](docs/i18n/he-IL.md) · [नेपाली](docs/i18n/ne-NP.md) · [Oʻzbek](docs/i18n/uz-UZ.md) · [Azərbaycan](docs/i18n/az-AZ.md) · [Қазақша](docs/i18n/kk-KZ.md) · [አማርኛ](docs/i18n/am-ET.md) · [ଓଡ଼ିଆ](docs/i18n/or-IN.md) · [မြန်မာ](docs/i18n/my-MM.md) · [ខ្មែរ](docs/i18n/km-KH.md) · [සිංහල](docs/i18n/si-LK.md) · [繁體中文](docs/i18n/zh-TW.md)
<!-- end languages -->

## Interface

In this sample repository, comparing r2 (A) with r5 (B) finds 12 differences. Select a change type to narrow the list or double-click a file to preview it.

![English revision history and comparison results](docs/screenshots/compare-en.png)

[View the Simplified Chinese interface](README.md#界面预览)

## Run

Each release includes its own .NET 10 runtime. Install a separate Subversion command-line client, preferably version 1.14. If `svn` is outside PATH and the standard TortoiseSVN or Homebrew directories, set `COMPARE_REVISIONS_SVN` to its absolute path.

- **Windows x64** — Run `CompareRevisions.exe`. TortoiseSVN users can enable its command-line tools in the installer.
- **macOS 14+** — Extract the Apple Silicon (arm64) or Intel (x64) archive and open `CompareRevisions.app`. Homebrew users can install the client with `brew install subversion`. These builds are cross-compiled, without Apple Developer ID signing or notarization. If macOS blocks a build, the project can be built from source on the Mac.
- **Linux x64** — Extract the tarball and run `./CompareRevisions/CompareRevisions`. Use a glibc desktop with X11 or XWayland, fontconfig and fonts covering your text. For Chinese text, install `fonts-noto-cjk` on Ubuntu.

For private repositories, authenticate and verify certificates with your local SVN client first. CompareRevisions uses the existing credential cache. Passwords and query parameters in repository URLs are rejected.

## Recent paths and settings

Click the arrow in the address field or press Alt + Down there. The list follows the field width and wraps long paths. Drag its bottom-right corner to resize it, or use **Auto size** to restore automatic sizing.

Click a path to load the log. Each row has controls to move it up or down, copy its full text, edit it, or remove it from history. **+** adds a path. Editing changes only the local history entry. You can undo the last removal. No working copy or SVN files are changed. Moving an entry pins the order. Turn off **Keep manual order** in the top-right **Settings** window to resume most recently used ordering. The history holds up to 12 paths.

**Settings** also controls the A/B swap animation, sound and volume. Both effects start enabled at 35% app volume. **Preview swap** uses sample revisions without changing your comparison. The sound is bundled offline. Windows uses system audio, macOS uses afplay, and Linux requires `libpulse0` and a PulseAudio-compatible server. Audio is optional.

## Compare

1. Drop a working copy into the window, choose **Browse** or enter a repository URL and press Enter. A versioned file is also supported. Press F5 to refresh HEAD. Search covers loaded entries. **Load more** fetches 100 older entries.
2. Right-click a log entry to **Set as revision A** or **Set as revision B**. Each command keeps the other revision unchanged. A single click only highlights a row. You can also type A and B directly, swap them, or Ctrl-click (⌘-click on Mac) multiple rows to use the lowest and highest revisions. Double-click a single entry to compare it with its predecessor.
3. Choose **Binary** for byte-by-byte comparison, **CRC** to compare sizes and CRC-32 checksums, or **Rules-based** for text normalization. CRC collisions are possible. Select Binary when you need exact confirmation.
4. Open **Rules & filters** to exclude filenames, folders or extensions in every mode. Enter one pattern per line. A bare name such as `Library` matches at any depth. Paths with slashes start at the comparison root. Examples include `/README.md`, `Assets/Temp`, `Assets/**/*.bak` and `.meta`. Use `?` for one character, `*` inside a path segment or `**` across folders. Right-click a result for quick exclusions.
5. Select **Compare**. Double-click a result to open the side-by-side view. Use F7 or Shift+F7 to jump between changes. The preview supports original text, rule alignment, whitespace markers, paged hex and SVN properties. Esc cancels long-running work.

Rules-based mode supports line endings, trailing and internal whitespace, blank lines, case, encoding and optional regular expressions. Each expression removes matching fragments from each line. A fully matched nonempty line is skipped. The defaults ignore line-ending style and trailing whitespace. Always check rules that may affect meaningful code or string literals.

Files are checked for UTF-8 and BOM-marked UTF-16/32. Legacy fallback options include GB18030, Big5, Shift-JIS, CP949, Windows-1252 and Windows-1251. Binary content, undecodable data or exceptionally long lines fall back to byte comparison. Large previews may be truncated. This does not truncate exports.

## Ignore change types

Open **Rules & filters → Ignore change types** and check any combination of **Added**, **Deleted**, **Modified** and **Properties only**. Choose **Save & apply** to refresh the current comparison. All four filters start unchecked, work in all comparison modes and are saved per repository path.

To keep only modified content, check **Added**, **Deleted** and **Properties only**. To keep new and modified content, check **Deleted** and **Properties only**. The direction is A → B. Swapping A and B reverses additions and deletions. **Modified** covers SVN content changes, including files with simultaneous property changes. **Properties only** also excludes entries where text rules leave only a property change.

The **Ignored** tab lists excluded paths and reasons. Excluded entries stay out of the difference count, exports and manifests. The result tabs only filter the current view. Exports always skip deleted items even if **Deleted** is unchecked.

## Compare images

Double-click a PNG, JPEG, WebP, BMP, GIF or ICO file to see the two revisions side by side. Each side shows the image format, dimensions and file size. The checkerboard marks transparency. Animated files show their first frame. New images appear on B and deleted images on A. Deleted items remain excluded from export.

Scroll to zoom both images, and drag to pan. **Fit to window** uses the same scale for both sides. **100%** maps each image pixel to one screen pixel. You can still switch to **Hex** or **SVN properties**. Each side is limited to 33,554,432 decoded pixels and 32,768 pixels per edge. An unreadable or oversized image shows a message on the affected side. Previewing leaves comparison rules and original export data unchanged.

## Export

Use **Export changes** or Ctrl/⌘ + E. Choose all eligible changes, filtered results or selected items. Selecting a newly added folder includes its eligible descendants. Choose B, A, both sides or manifests only. Choose an existing parent folder. Each export creates a separate subfolder and retains relative paths under `A_r…` and `B_r…`.

**Deletions are always skipped**, including in A-only and two-sided exports. They remain visible in the comparison. Equal, ignored and failed entries are also excluded. Selecting only deleted entries produces no output. `changes.csv` uses the current interface language. `manifest.json` uses stable field names. Both may contain private paths or configuration. Review them before sharing.

Files come from `svn cat --ignore-keywords`. Comparison rules never alter the exported bytes. The manifests identify changes to SVN properties. Exports do not restore working copy metadata, property values or executable bits.

## Edit an existing translation

1. Choose your language at the top right. Go to **Settings → Language → Open language folder**. The first visit creates a copy of the active translation, such as `en-US.json`. Existing files are preserved.
2. Open the file in a text editor. Change the values on the right and save as UTF-8. This complete example overrides just two strings. You can also replace their values in the full template.

```json
{
  "SearchFiles": "Find a file or path",
  "Loaded": "Loaded {0} commits"
}
```

3. Click **Reload translations** and close Settings. Check the search prompt above the file list. Missing keys use the built-in translation. To reset the wording, move the file out of the language folder and reload.

![The Open language folder and Reload translations buttons in Settings](docs/screenshots/languages-en.png)

## Add a language

1. Save the [Danish example](docs/examples/da-DK.json) or copy `da-DK.json` from the extracted package’s `docs/examples` folder. Place the file directly in the folder opened by **Settings → Open language folder**.
2. Click **Reload translations**, close Settings and select **Dansk (da-DK)** at the top right. The Compare button now reads **Sammenlign**. The sample is a partial translation. Missing entries use English. The app remembers your choice on restart.
3. To make your own pack, name the file after its language code, such as `da-DK.json` or `sr-Latn-RS.json`. Set `NativeName` to the language’s name in that language. Start with a few labels or switch to English and open the language folder to copy the complete `en-US.json` template. Reusing an existing code overrides that language.

**If a file fails to load**, check the filename and error in Settings. Use one UTF-8 JSON object with unique keys. Keep placeholders such as `{0}`, `{1}` and `{0:X}` intact. You can change their order. Each file can be up to 1 MiB. A broken edit keeps the last valid translation for this session while other valid files still load.

Move a custom pack out of the folder and reload to remove it. Removing the active pack switches back to System. Share only the translation JSON. Your `settings.json` can contain private paths.

## Scope and local data

This tool compares committed snapshots only. A working copy supplies its repository URL. Local edits, unversioned files and independent externals are outside the comparison. Only candidates reported by SVN are examined, so the Equal filter excludes files SVN already knew were unchanged. Renames usually appear as deletion and addition.

The application only runs read-only SVN operations. Settings and recent locations are stored in `CompareRevisions/settings.json` beneath local application data, or in `COMPARE_REVISIONS_HOME` if set. The temporary content cache is removed on normal exit.

To build, install the .NET 10 SDK and use `dotnet build CompareRevisions.slnx -c Release`. Run `dotnet run --project src/CompareRevisions -c Release`. Tests in `tests/` require `svn` and `svnadmin` and use private temporary file repositories. Desktop tests require a graphical session. Run `python build/package.py` with Python 3.11+ to publish packages.
