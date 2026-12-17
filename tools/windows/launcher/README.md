# NMRduino Windows launcher v1

Run **Prepare-3.41.cmd** from the project root on Windows 11 with Qt 5.15.2 MinGW x64 and Inno Setup 7 installed. This builds the GUI, packages the portable ZIP, and inserts its SHA-256 into a temporary copy of Launcher.cs. The launcher self-test checks the version, architecture, extraction rules and hash before Setup is compiled. Do not compile the template directly. See [release instructions](../../../docs/releasing.md).

The new installer bundles 3.41 for offline use. The simulated preview refers to a hypothetical 3.42.

## Operation

The per-user installer adds the launcher, logo, shortcuts and offline ZIP. The existing GUI 3.40 installer can coexist. Its old version-specific shortcut bypasses update checks. Use the new NMRduino shortcut for updates.

The launcher searches its own folders, the earlier per-user installer folders and NMRduino folders immediately under home, Desktop and Downloads. On first use, check that the displayed path belongs to an installation you trust. Locate another extracted distribution with the file picker if necessary. Only a previously selected path opens automatically. If that path disappears, choose another.

The launcher checks up to 1,000 public GitHub releases with a 5.5 second check timeout. It compares dotted numeric versions rather than publication dates. It ignores draft and prerelease entries, launcher tags, source-only releases and ZIPs without a digest or checksum list. It treats the pinned 3.41 ZIP as the baseline. If the check fails, the selected build remains usable. The launcher checks at startup only. It never replaces an active GUI or forces a process to exit.

An update is optional. The previous installation remains in place. The selected path changes only after the new process displays a window. An existing portable _config.ini is copied to a fresh installation. The regular home settings stay shared. Switching versions does not restore earlier settings or data. Back up settings before testing. Relative paths such as ./trash/ follow the GUI working directory and can differ between versions. Use a permanent absolute acquisition directory.

Launcher state and downloaded GUI folders live in %LOCALAPPDATA%\NMRduino\Launcher. The launcher itself lives in %LOCALAPPDATA%\Programs\NMRduino\Launcher. Uninstalling the launcher removes its installed files and shortcuts and leaves downloaded builds, state and user files intact. Inspect those folders for experimental data before manually removing obsolete builds.

## Compatibility

Windows updates require a published stable numeric release with a matching nmrduino-VERSION-win64.zip, a top-level folder of the same stem, and a GitHub SHA-256 digest or SHA256SUMS.txt. The executable version must agree with the tag. The launcher never overwrites the active installation. The setup and launcher were tested with the 3.40 payload. Test the new 3.41 package on Windows before publication.
