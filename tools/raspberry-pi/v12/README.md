# NMRduino launcher for Raspberry Pi OS Desktop

Extract the ZIP and double-click **NMRduino launch.sh**. Choose **Execute** if the file manager asks. Keep the extracted files together.

Use the version selector to keep a detected build, browse for a build elsewhere, or download and compile the latest release. Optional settings import, build progress, and cleanup are in the same window. The first screen shows the firmware download only when you choose an older GUI. **Continue and open** opens the selected app after setup. After compiling a new version, any available cleanup is optional.

The application-menu shortcut checks for updates. You can open the installed version, update and open, or skip the offered version until a newer one arrives. If GitHub is unavailable, the installed GUI opens.

Existing settings are reused or copied into the new version and backed up. Data and pulse-sequence folders stay in place. The cleanup section moves selected older installer-managed versions to Trash.

The launcher uses Python GTK 3. If needed, install **python3-gi** and **gir1.2-gtk-3.0** using Add / Remove Software. On a first build, PolicyKit may open a separate desktop authorization dialog for build dependencies.
