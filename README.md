# NMRduino GUI 3.41

| Platform | Download | First use |
| --- | --- | --- |
| Windows 11 (64-bit) | **[Download Windows installer](https://github.com/NMRduino/NMRduino-GUI/releases/download/3.41/NMRduino-Windows-Installer-v1.exe)** | Run Setup and open **NMRduino** from Start. |
| Raspberry Pi OS Desktop | **[Download Raspberry Pi installer](https://github.com/NMRduino/NMRduino-GUI/releases/download/3.41/NMRduino-Pi-Installer-v12.zip)** | Extract the ZIP and open **NMRduino launch.sh**. |

Both launchers check for updates. You can keep your installed version.

<details>
<summary>Portable download, source code and release notes</summary>

- [Windows 3.41 portable ZIP](https://github.com/NMRduino/NMRduino-GUI/releases/download/3.41/nmrduino-3.41-win64.zip)
- [Release notes and source archives](https://github.com/NMRduino/NMRduino-GUI/releases/tag/3.41) · [SHA-256 checksums](https://github.com/NMRduino/NMRduino-GUI/releases/download/3.41/SHA256SUMS.txt)
- [Build instructions](docs/build-from-source.md) · [Changelog](CHANGELOG.md)
- [GUI source](src/) · [Windows launcher](tools/windows/launcher/) · [Raspberry Pi launcher](tools/raspberry-pi/v12/)

</details>

NMRduino GUI is the desktop software for the [NMRduino spectrometer](https://github.com/NMRduino/NMRduino). It includes three tools for running experiments: Spectrum Analyzer, Pulse and Acquire, and Task Scheduler.

## Windows 11

The launcher includes GUI 3.41 for offline installation. Use **NMRduino versions** in Start to switch builds, find a portable installation or restore update reminders. Use the **NMRduino** shortcut for update checks. A version-specific shortcut or the portable executable opens the GUI directly.

For the portable ZIP, choose **Extract All** and open `nmrduino.exe` inside the extracted folder. Keep the DLLs and plugins alongside it. Back up your settings before changing versions.

## Raspberry Pi OS Desktop

1. Extract the Raspberry Pi installer ZIP on your Pi.
2. Open the extracted folder, double-click **NMRduino launch.sh**, and choose **Execute** if asked.
3. Choose **Open current version** if your build is detected, or **Download and compile** to install the latest GUI. Click **Continue and open**.

The launcher adds NMRduino to the application menu and checks for GUI updates when you open it. It carries forward your settings and keeps your data and pulse sequences in place. Raspberry Pi OS Desktop is required. If the launcher reports missing GTK packages, install **python3-gi** and **gir1.2-gtk-3.0** using **Add / Remove Software**.

## Source and releases

See [Manual build instructions](docs/build-from-source.md) for Raspberry Pi and Windows. For other versions, see [GUI releases](https://github.com/NMRduino/NMRduino-GUI/releases) and the [changelog](CHANGELOG.md).

## Connect the spectrometer

The Teensy requires NMRduino firmware **1.2.0 or later**. If you need to install or update the firmware, open the [latest NMRduino firmware release](https://github.com/NMRduino/NMRduino/releases/latest) and download the `.hex` file listed under **Assets**. Use [Teensy Loader](https://www.pjrc.com/teensy/loader.html) to flash it to the board.

Connect the NMRduino by USB before starting the GUI. If one device matches the configured vendor and product IDs (defaults 5824 and 1155), the GUI connects and displays its serial number. If several devices match, choose the serial number in the **NMRduino** side panel and click **Reconnect**. Select **NMRduino** as the acquisition device for your experiment.

You can also try the software before connecting a spectrometer. Open **Spectrum Analyzer** and select **Test DAQ** to use the simulated device.

To connect a Twinleaf CSB current supply, open **File → Add a device → Twinleaf CSB** and select its serial number. The list shows available serial ports with USB vendor ID 1155 and product ID 22336. Once the port opens, the GUI displays the CSB panel.

## Settings and logs

The GUI stores settings and logs in `%USERPROFILE%\.NMRduino\` on Windows and `~/.NMRduino/` on Raspberry Pi. If you prefer to keep them with the program, place a `_config.ini` file alongside the executable to enable portable mode.

On Raspberry Pi, the default working directory is the current user’s configured Desktop folder under `data/yyMMdd`. Pulse and Acquire opens its file chooser in `~/PulseSequences`, which the GUI creates at startup. The default Pulse and Acquire timeout is 60 seconds.

## License

NMRduino GUI is licensed under [GPL-3.0](LICENCE).

To build the GUI, use the open-source Qt 5.15 development packages. The Qt modules used by NMRduino GUI are available under open-source terms compatible with GPLv3. On Raspberry Pi OS, the packages listed in the [manual build instructions](docs/build-from-source.md#1-install-the-build-tools) are sufficient. An educational or commercial Qt licence is optional.

The bundled QCustomPlot 2.0.1 is licensed under GPLv3 or later. When redistributing binaries that include Qt libraries or plugins, include the applicable licence texts and notices and provide access to the corresponding source for the versions shipped. See [Qt’s open-source licensing guidance](https://www.qt.io/development/open-source-lgpl-obligations) and the [QCustomPlot licence notice](src/plots/qcustomplot.h).
