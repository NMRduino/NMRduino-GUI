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

You can do this from the same terminal. The commands below download the 3.40 source archive and extract it into your home directory.

```bash
cd ~ && curl -fL --retry 2 -o nmrduino-3.40.tar.gz https://codeload.github.com/NMRduino/NMRduino-GUI/tar.gz/refs/tags/3.40 && tar -xzf nmrduino-3.40.tar.gz
```

### 3. Compile the GUI

Run the following commands and wait for the build to finish. This step can take several minutes on a Pi.

```bash
mkdir -p ~/NMRduino-GUI-3.40/build
cd ~/NMRduino-GUI-3.40/build
/usr/lib/qt5/bin/qmake ../src/NMRduino.pro CONFIG+=release && make
```

### 4. Start the GUI

Once the terminal prompt returns after a successful build, run:

```bash
~/NMRduino-GUI-3.40/build/nmrduino
```

You only need to compile the GUI once. The next time you want to use it, open a terminal and run that last command.

## Windows

If you want to build the Windows version yourself, open `src/NMRduino.pro` in Qt Creator, select a Qt 5.15.2 kit with a C++14 compiler, and build in **Release** mode. The MinGW 64-bit kit statically links the MinGW runtime. MSVC is also supported.

To create a distributable ZIP with MinGW, run the following command from the repository root in PowerShell. Adjust the two paths to match your Qt and MinGW installations.

```powershell
.\tools\windows_deploy.ps1 -QtDir "E:\Qt\5.15.2\mingw81_64" -MingwDir "E:\Qt\Tools\mingw810_64"
```

The script builds the GUI, collects its runtime dependencies and Qt plugins, and writes the package to `dist\`. It then launches the packaged executable to check that it starts.

See the [license notes](../README.md#license) for redistribution requirements.
