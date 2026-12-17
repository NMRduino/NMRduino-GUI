# Build NMRduino GUI from source

[Back to installation and downloads](../README.md)

## Raspberry Pi

These instructions are for Raspberry Pi OS with desktop, including on the Raspberry Pi 400. If you are preparing a new SD card, use [Raspberry Pi Imager](https://www.raspberrypi.com/software/) and choose a username and password under **Customisation → User**. You will use that password when `sudo` prompts for it.

### 1. Install the build tools

Open a terminal on the Pi and run the following commands. This installs the compiler, Qt 5, and the serial-port library used to communicate with the spectrometer.

```bash
sudo apt update
sudo apt install build-essential curl qt5-qmake qtbase5-dev libqt5serialport5-dev libqt5svg5
```

### 2. Download the source code

You can do this from the same terminal. The commands below download the 3.41 source archive and extract it into your home directory.

```bash
cd ~ && curl -fL --retry 2 -o nmrduino-3.41.tar.gz https://codeload.github.com/NMRduino/NMRduino-GUI/tar.gz/refs/tags/3.41 && tar -xzf nmrduino-3.41.tar.gz
```

### 3. Compile the GUI

Run the following commands and wait for the build to finish. This step can take several minutes on a Pi.

```bash
mkdir -p ~/NMRduino-GUI-3.41/build
cd ~/NMRduino-GUI-3.41/build
/usr/lib/qt5/bin/qmake ../src/NMRduino.pro CONFIG+=release && make
```

### 4. Start the GUI

Once the terminal prompt returns after a successful build, run:

```bash
~/NMRduino-GUI-3.41/build/nmrduino
```

You only need to compile the GUI once. The next time you want to use it, open a terminal and run that last command.

## Windows 11 (64-bit)

Open `src/NMRduino.pro` in Qt Creator. Choose **Desktop Qt 5.15.2 MinGW 64-bit**, select **Release** and build. The 3.41 Windows packages use MinGW 8.1.0 x64. Install the Qt Serial Port and SVG components with the desktop kit.

For the combined package, run **Prepare-3.41.cmd** from the repository root. See [release instructions](releasing.md) and [launcher source](../tools/windows/launcher). The build uses the installed Qt and MinGW libraries. The adjacent DLLs are required even when some compiler runtimes are statically linked.

See the [license notes](../README.md#license) for redistribution requirements.
