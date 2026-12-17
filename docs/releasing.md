# Publishing NMRduino GUI 3.41

3.41 is a packaging release. The GUI code matches 3.40 except for the project version. Keep tag 3.40 on its original commit. Use a single new tag, **3.41**, on the commit containing the new version and both launchers. Never rename an old binary to advertise a new version.

## Build locally

1. Extract the entire folder on the Windows build PC, preferably to a short path such as C:\NMR341. If Windows blocks downloaded scripts, review their contents and use Properties → Unblock on the trusted archive before extracting again.
2. Run **Prepare-3.41.cmd**. It uses Qt 5.15.2 MinGW x64, MinGW 8.1.0, the Windows .NET Framework compiler and Inno Setup 7. The default paths are C:\Qt\5.15.2\mingw81_64 and C:\Qt\Tools\mingw810_64. Override with QT341, MINGW341 and ISCC341 if needed. If prompted, select ISCC.exe in the Inno Setup directory.
3. Review the four files under dist/3.41. These are the only release uploads. The build stage under dist is disposable. Move an old dist/3.41 aside before rebuilding. The GUI source and the tracked launcher template stay unchanged.
4. Verify 3.41 in the portable application and through the installed launcher. Try a clean Windows PC, Test DAQ, hardware acquisition, the upgrade from 3.40, offline launch, settings, version switching and uninstall. Check the Pi launcher can use an existing installation. Review the runtime notices against the actual Qt and MinGW kit, including winpthreads and embedded third-party components. The included notices are a starting point. Complete any changes before rebuilding. This recipe produces unsigned files.

## Push from GitHub Desktop

Fetch and pull development in NMRduino/NMRduino-GUI. Begin with a clean checkout. Check the project author and email in GitHub Desktop. Copy the contents of the supplied NMRduino-GUI folder into the checkout, excluding dist and any personal files. Merge folders. If the branch has newer work, reconcile it before committing. Verify that only the VERSION line changes under src and that the launchers, build files and documentation are included. Keep the existing .git directory. Suggested summary **Package GUI 3.41 with Windows v1 and Raspberry Pi v12 launchers**. Commit and push to development, or merge the PR if branch protection requires it.

## Upload a draft

From the same directory where you built the assets, run **Upload-draft-3.41.cmd**. It needs GitHub CLI signed in with release access to upload automatically. GitHub Desktop and GitHub CLI have separate authentication. The script compares the release inputs with the development commit and uploads a draft pinned to that commit. It never publishes or replaces a release. If a draft or tag already exists, inspect it before proceeding.

Without authenticated GitHub CLI, use the browser fallback. Choose **Create new tag** → **3.41** on the pushed development commit. Use **NMRduino GUI 3.41 for Windows 11 and Raspberry Pi** as the title. Paste [the Markdown notes](release-3.41.md) into the release description. Attach all four files inside dist/3.41 individually. GitHub generates the source archives from the tagged commit. No separate source upload is needed.

## Publish and verify

Check the draft contents. Make 3.41 the latest stable GUI release when ready. The README links are public only once the release is published. Minimise the gap between pushing the homepage and publication. Run **Check-downloads-3.41.cmd** after publication to fetch all four public downloads and compare their hashes. Check the release source archives and both homepage buttons while signed out. A draft cannot be used for testing public download URLs.
