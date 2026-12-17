import fcntl
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys
import tarfile
import tempfile
import threading
from urllib.request import Request, urlopen

import gi
gi.require_version("Gtk", "3.0")
gi.require_version("GdkPixbuf", "2.0")
from gi.repository import GdkPixbuf, Gio, GLib, Gtk

HOME = Path.home()
ROOT = HOME / ".local/share/nmrduino"
CURRENT = ROOT / "current"
LOG = ROOT / "install.log"
ASSETS = Path(__file__).resolve().parent
REPO = "NMRduino/NMRduino-GUI"
FIRMWARE = "https://github.com/NMRduino/NMRduino/releases/latest"
PACKAGES = ("build-essential", "qt5-qmake", "qtbase5-dev", "libqt5serialport5-dev", "libqt5svg5")


def version(tag):
    if not re.fullmatch(r"v?[0-9]+(?:\.[0-9]+){1,3}", tag):
        return ()
    return tuple(map(int, tag.lstrip("v").split("."))) + (0,) * (3 - tag.count("."))


def read(path):
    return path.read_text().strip() if path.is_file() else ""


def request(url):
    return urlopen(Request(url, headers={"User-Agent": "NMRduino-Pi-Launcher"}), timeout=5)


def latest_gui():
    url = f"https://api.github.com/repos/{REPO}/tags?per_page=100"
    tags = []
    for _ in range(5):
        with request(url) as response:
            tags.extend(item["name"] for item in json.load(response))
            next_page = re.search(r'<(https://api\.github\.com/[^>]+)>; rel="next"',
                                  response.headers.get("Link", ""))
        if not next_page:
            return max((tag for tag in tags if version(tag)), key=version)
        url = next_page[1]
    raise RuntimeError("Could not finish checking release tags.")


def executable(folder):
    for path in (folder / "nmrduino", folder / "build/nmrduino"):
        if path.is_file() and os.access(path, os.X_OK):
            return path
    return None


def build_version(binary):
    tag = read(binary.parent / "version")
    if version(tag):
        return tag
    for project in (binary.parent / "src/NMRduino.pro", binary.parent.parent / "src/NMRduino.pro"):
        match = re.search(r"^\s*VERSION\s*=\s*(v?[\d.]+)", read(project), re.M)
        if match and version(match[1]):
            return match[1]
    return ""


def detect_builds():
    locations = {HOME, HOME / "Desktop", HOME / "Downloads"}
    if shutil.which("xdg-user-dir"):
        for name in ("DESKTOP", "DOWNLOAD"):
            location = subprocess.check_output(["xdg-user-dir", name], text=True).strip()
            if location:
                locations.add(Path(location))
    folders = [CURRENT]
    for location in sorted(locations):
        folders.extend(sorted(location.glob("NMRduino*")))
    builds = {}
    for folder in folders:
        binary = executable(folder)
        if binary:
            tag = build_version(binary)
            if tag:
                builds.setdefault(version(tag), (tag, binary))
    return sorted(builds.values(), key=lambda build: version(build[0]), reverse=True)


def setup_options(tag, builds):
    options = []
    for found, binary in builds:
        if tag and version(found) == version(tag):
            label = f"Open current version ({found})"
        elif tag and version(found) < version(tag):
            label = f"Use existing NMRduino {found} (older version)"
        else:
            label = f"Use existing NMRduino {found}"
        options.append((label, (found, binary)))
    if tag:
        current = next((i for i, (_, (found, _)) in enumerate(options)
                        if version(found) == version(tag)), None)
        if current is not None:
            options.insert(0, options.pop(current))
        options.insert(0 if current is None else 1,
                       (f"Download and compile {tag}", (tag, None)))
    options.append(("Browse for an existing build…", ("", None)))
    return options


def download(stage, tag):
    with request(f"https://codeload.github.com/{REPO}/tar.gz/refs/tags/{tag}") as response:
        archive_path = stage / "source.tar.gz"
        with archive_path.open("wb") as target:
            shutil.copyfileobj(response, target)
    with tarfile.open(archive_path) as archive:
        for entry in archive.getmembers():
            path = Path(entry.name)
            if path.is_absolute() or ".." in path.parts or not (entry.isfile() or entry.isdir()):
                raise RuntimeError(f"Unexpected archive entry: {entry.name}")
        archive.extractall(stage)
    return next(stage.glob("NMRduino-GUI-*/src/NMRduino.pro"))


def install(tag, binary, config, report):
    if not version(tag):
        raise RuntimeError("Select a valid version.")
    if subprocess.run(["pgrep", "-u", str(os.getuid()), "-x", "nmrduino"],
                      stdout=subprocess.DEVNULL).returncode == 0:
        raise RuntimeError("Close the running NMRduino app so it can save its settings, then retry.")
    with tempfile.TemporaryDirectory(dir=ROOT) as temp, LOG.open("w") as log:
        stage = Path(temp)

        def run(args, cwd=None):
            subprocess.run(args, cwd=cwd, stdout=log, stderr=subprocess.STDOUT, check=True)

        if binary is None:
            report(f"Downloading NMRduino {tag}…")
            project = download(stage, tag)
            missing = [pkg for pkg in PACKAGES if subprocess.run(
                ["dpkg-query", "-W", "-f=${Status}", pkg], capture_output=True,
                text=True).stdout != "install ok installed"]
            if missing:
                report("Waiting for approval to install build packages…")
                run(["pkexec", "/usr/bin/apt-get", "update"])
                run(["pkexec", "/usr/bin/apt-get", "-y", "install", *missing])
            report(f"Compiling NMRduino {tag}…")
            run(["/usr/lib/qt5/bin/qmake", str(project), "CONFIG+=release"], stage)
            run(["make", "-j2"], stage)
            binary = executable(stage)
            if binary is None:
                raise RuntimeError("The build did not produce an executable.")
        if subprocess.run(["pgrep", "-u", str(os.getuid()), "-x", "nmrduino"],
                          stdout=subprocess.DEVNULL).returncode == 0:
            raise RuntimeError("NMRduino opened during setup. Close it and retry.")
        report("Saving settings and the application-menu shortcut…")
        portable = config or binary.parent / "_config.ini"
        if not portable.is_file():
            portable = CURRENT / "_config.ini"
        shared = HOME / ".NMRduino/_config.ini"
        settings = portable if portable.is_file() else shared
        if settings.is_file():
            with tempfile.NamedTemporaryFile(prefix="config-backup.", suffix=".ini",
                                             dir=ROOT, delete=False) as backup:
                shutil.copyfile(settings, backup.name)
        (HOME / "PulseSequences").mkdir(exist_ok=True)
        active = executable(CURRENT)
        if active and active.resolve() == binary.resolve() and not config:
            release = CURRENT.resolve()
        else:
            release = Path(tempfile.mkdtemp(prefix=f"release-{tag}.", dir=ROOT))
            shutil.copy2(binary, release / "nmrduino")
            if portable.is_file():
                shutil.copyfile(portable, release / "_config.ini")
            (release / "version").write_text(tag + "\n")
        for name in ("NMRduino launch.sh", "launcher.py", "nmrduino.png"):
            source, target = ASSETS / name, ROOT / name
            if source.resolve() != target.resolve():
                shutil.copy2(source, stage / name)
                (stage / name).replace(target)
        launch = str(ROOT / "NMRduino launch.sh").replace("%", "%%")
        for char in ('\\', '"', '`', '$'):
            launch = launch.replace(char, '\\' * (4 if char == '\\' else 2) + (char if char != '\\' else ''))
        menu = Path(os.environ.get("XDG_DATA_HOME") or HOME / ".local/share") / "applications"
        menu.mkdir(parents=True, exist_ok=True)
        (menu / "NMRduino.desktop").write_text(
            f'[Desktop Entry]\nType=Application\nName=NMRduino\nExec="{launch}" --launch\n'
            f'Icon={ROOT / "nmrduino.png"}\nTerminal=false\nCategories=Education;\n')
        (stage / "current").symlink_to(release)
        (stage / "current").replace(CURRENT)


class Launcher(Gtk.Window):
    def __init__(self, launch_mode):
        super().__init__(title="NMRduino")
        self.launch_mode = launch_mode
        self.busy = False
        self.app_opened = False
        self.latest = ""
        self.firmware_requested = False
        self.firmware_tag = ""
        self.set_default_size(480, -1)
        self.set_icon_from_file(str(ASSETS / "nmrduino.png"))
        # A custom titlebar makes GTK request client-side decorations on
        # Wayland. Hiding the widget removes the titlebar's allocated space.
        hidden_titlebar = Gtk.Box()
        hidden_titlebar.set_no_show_all(True)
        self.set_titlebar(hidden_titlebar)
        hidden_titlebar.hide()
        self.set_position(Gtk.WindowPosition.CENTER)
        screen = self.get_screen()
        visual = screen.get_rgba_visual()
        rounded = visual is not None and screen.is_composited()
        if rounded:
            self.set_visual(visual)
        self.set_name("nmrduino-launcher")
        css = Gtk.CssProvider()
        window_css = b"""
            window#nmrduino-launcher {
                background-color: #000;
                background-image: none;
                border-radius: 17px;
            }
            window#nmrduino-launcher decoration {
                background-color: transparent;
                background-image: none;
                border-radius: 17px;
            }
            #launcher-close {
                margin: 9px;
                min-width: 27px;
                min-height: 27px;
                border-radius: 14px;
            }
            #launcher-close:hover { background: #262a32; }
            #release-status {
                font-family: "DejaVu Sans", sans-serif;
                font-weight: 600;
                font-size: 13pt;
                color: #f4f7fb;
                padding: 0;
            }
            #launcher-content combobox > box > button,
            #launcher-content filechooserbutton > button,
            #launcher-content entry,
            #launcher-content button.launcher-action {
                min-height: 30px;
                padding: 6px 14px;
                border: 1px solid #323640;
                border-radius: 13px;
                background: #171a20;
                color: #eff3fa;
            }
            #launcher-content button.launcher-action:hover,
            #launcher-content combobox > box > button:hover {
                background: #242a35;
            }
            #launcher-content button.launcher-action.suggested-action {
                background: #aaceff;
                color: #101d32;
                border-color: #aaceff;
                font-weight: 700;
            }
            #launcher-content button.launcher-action.suggested-action:hover {
                background: #c9e0ff;
            }
            #launcher-content button:focus,
            #launcher-content entry:focus {
                outline: 2px solid #83b6f8;
                outline-offset: 2px;
            }
            #launcher-content expander title {
                color: #b8c0cd;
                padding: 5px 0;
            }
            #launcher-content button.link { color: #aaceff; }
            #launcher-content progressbar trough {
                min-height: 7px;
                border-radius: 5px;
                background: #242a35;
            }
            #launcher-content progressbar progress {
                min-height: 7px;
                border-radius: 5px;
                background: #aaceff;
            }
        """
        if not rounded:
            window_css += b"""
                window#nmrduino-launcher,
                window#nmrduino-launcher decoration { border-radius: 0; }
            """
        css.load_from_data(window_css)
        Gtk.StyleContext.add_provider_for_screen(
            screen, css, Gtk.STYLE_PROVIDER_PRIORITY_APPLICATION)
        self.connect("delete-event", self.close_window)
        self.connect("destroy", Gtk.main_quit)
        overlay = Gtk.Overlay()
        overlay.set_name("launcher-card")
        self.add(overlay)
        self.page = Gtk.Box(orientation=Gtk.Orientation.VERTICAL, spacing=22)
        self.page.set_margin_start(32)
        self.page.set_margin_end(32)
        self.page.set_margin_top(28)
        self.page.set_margin_bottom(28)
        overlay.add(self.page)
        close = Gtk.Button.new_from_icon_name("window-close-symbolic", Gtk.IconSize.BUTTON)
        close.set_name("launcher-close")
        close.set_relief(Gtk.ReliefStyle.NONE)
        close.set_halign(Gtk.Align.END)
        close.set_valign(Gtk.Align.START)
        close.set_tooltip_text("Close")
        close.get_accessible().set_name("Close")
        close.connect("clicked", lambda _: self.close())
        overlay.add_overlay(close)
        self.message = Gtk.Label(xalign=0, wrap=True)
        self.message.set_name("release-status")
        # A short brand row keeps the controls close to the release heading.
        heading = Gtk.Box(orientation=Gtk.Orientation.HORIZONTAL, spacing=16)
        heading.set_margin_end(20)
        logo_asset = GdkPixbuf.Pixbuf.new_from_file_at_scale(
            str(ASSETS / "nmrduino.png"), 64, 64, True)
        logo = Gtk.Image.new_from_pixbuf(logo_asset)
        heading.pack_start(logo, False, False, 0)
        heading.pack_start(self.message, True, True, 0)
        self.page.pack_start(heading, False, False, 0)
        self.body = Gtk.Box(orientation=Gtk.Orientation.VERTICAL, spacing=12)
        self.body.set_name("launcher-content")
        self.page.pack_start(self.body, True, True, 0)
        self.show_all()
        self.message.set_text("Checking for updates…")
        self.task(latest_gui, self.releases_checked, lambda _: self.releases_checked(""))

    def close_window(self, *_):
        if self.busy:
            return True
        if self.launch_mode and executable(CURRENT):
            self.open_app()
            return True
        return False

    def task(self, work, complete, failed):
        self.busy = True

        def deliver(callback, result):
            self.busy = False
            callback(result)
            return False

        def background():
            try:
                result = work()
            except Exception as err:
                GLib.idle_add(deliver, failed, str(err))
            else:
                GLib.idle_add(deliver, complete, result)

        threading.Thread(target=background, daemon=True).start()

    def clear(self):
        for widget in self.body.get_children():
            widget.destroy()

    def button(self, label, handler, primary=False):
        widget = Gtk.Button(label=label)
        widget.get_style_context().add_class("launcher-action")
        if primary:
            widget.get_style_context().add_class("suggested-action")
            widget.set_halign(Gtk.Align.END)
            widget.set_margin_top(6)
        widget.connect("clicked", handler)
        self.body.pack_start(widget, False, False, 0)
        widget.show()
        return widget

    def open_app(self, *_):
        if self.start_app():
            self.destroy()

    def start_app(self):
        binary = executable(CURRENT)
        if not binary:
            self.message.set_text("No installed NMRduino executable was found.")
            return False
        try:
            subprocess.Popen([str(binary.resolve())], cwd=HOME, start_new_session=True)
        except OSError as err:
            self.message.set_text(str(err))
            return False
        self.app_opened = True
        return True

    def releases_checked(self, tag):
        self.latest = tag
        installed = read(CURRENT / "version")
        skipped = read(ROOT / "skipped-version")
        if self.launch_mode and executable(CURRENT):
            if not tag or version(tag) <= max(version(installed), version(skipped)):
                self.open_app()
                return
            self.message.set_text(f"NMRduino {tag} is available. You have {installed}.")
            self.button("Update and open", lambda _: self.begin(tag), True)
            self.button("Open installed version", self.open_app)
            self.button("Don’t remind me again for this version", self.skip)
            return
        self.setup()

    def skip(self, *_):
        (ROOT / "skipped-version").write_text(self.latest + "\n")
        self.open_app()

    def setup(self, *_):
        self.clear()
        tag = self.latest
        self.message.set_text(f"NMRduino latest GUI release: {tag}" if tag else
                              "GitHub is unavailable. You can use an existing build.")
        builds = detect_builds()
        self.choice = Gtk.ComboBoxText()
        options = setup_options(tag, builds)
        self.choices = [build for _, build in options]
        for label, _ in options:
            self.choice.append_text(label)
        self.choice.set_active(0)
        self.body.pack_start(self.choice, False, False, 0)
        self.folder = Gtk.FileChooserButton(title="Choose the project or build folder",
                                           action=Gtk.FileChooserAction.SELECT_FOLDER)
        self.folder.set_current_folder(str(HOME))
        self.body.pack_start(self.folder, False, False, 0)
        self.manual_version = Gtk.Entry(placeholder_text="Version of selected build, e.g. 3.40")
        self.body.pack_start(self.manual_version, False, False, 0)
        self.config = Gtk.FileChooserButton(title="Optional settings file")
        config_filter = Gtk.FileFilter()
        config_filter.set_name("INI settings files")
        config_filter.add_pattern("*.ini")
        self.config.add_filter(config_filter)
        settings = Gtk.Expander(label="Import settings from a different file")
        settings.add(self.config)
        self.body.pack_start(settings, False, False, 0)
        self.firmware_link = Gtk.LinkButton.new_with_label(FIRMWARE, "Check Teensy firmware")
        self.body.pack_start(self.firmware_link, False, False, 0)
        self.button("Continue and open", self.selected, True)
        self.choice.connect("changed", self.show_picker)
        self.folder.connect("file-set", self.show_picker)
        self.manual_version.connect("changed", self.show_picker)
        self.body.show_all()
        self.show_picker()

    def show_picker(self, *_):
        tag, binary = self.choices[self.choice.get_active()]
        custom = not tag
        self.folder.set_visible(custom)
        if custom:
            folder = self.folder.get_filename()
            binary = executable(Path(folder)) if folder else None
            if binary:
                tag = build_version(binary)
            self.manual_version.set_visible(bool(binary and not tag))
            tag = tag or self.manual_version.get_text().strip()
        else:
            self.manual_version.hide()
        older = bool(binary and version(tag) and self.latest and
                     version(tag) < version(self.latest))
        self.firmware_link.set_visible(older)
        if self.firmware_tag:
            self.firmware_link.set_label(f"Teensy firmware {self.firmware_tag} · Downloads")
        if older and not self.firmware_requested:
            self.firmware_requested = True
            threading.Thread(target=self.check_firmware, daemon=True).start()

    def check_firmware(self):
        try:
            with request("https://api.github.com/repos/NMRduino/NMRduino/releases/latest") as data:
                tag = json.load(data)["tag_name"]
        except (OSError, ValueError, KeyError):
            return
        GLib.idle_add(self.show_firmware_version, tag)

    def show_firmware_version(self, tag):
        self.firmware_tag = tag
        if hasattr(self, "firmware_link") and self.firmware_link.get_parent():
            self.firmware_link.set_label(f"Teensy firmware {tag} · Downloads")
        return False

    def selected(self, *_):
        tag, binary = self.choices[self.choice.get_active()]
        if not tag:
            picked = self.folder.get_filename()
            binary = executable(Path(picked)) if picked else None
            if not binary:
                self.message.set_text("Choose an NMRduino project or build folder.")
                return
            tag = build_version(binary) or self.manual_version.get_text().strip()
            if not version(tag):
                self.message.set_text("Enter the version of the selected build.")
                return
        config = self.config.get_filename()
        self.begin(tag, binary, Path(config) if config else None)

    def begin(self, tag, binary=None, config=None):
        self.clear()
        self.message.set_text("Preparing NMRduino…")
        progress = Gtk.ProgressBar()
        self.body.pack_start(progress, False, False, 0)
        progress.show()

        def animate():
            if not self.busy:
                return False
            progress.pulse()
            return True

        def report(message):
            GLib.idle_add(self.message.set_text, message)

        def work():
            install(tag, binary, config, report)
            if self.latest and version(tag) < version(self.latest):
                (ROOT / "skipped-version").write_text(self.latest + "\n")
        def complete(_):
            if binary is not None:
                if not self.start_app():
                    self.failed(self.message.get_text())
                else:
                    self.destroy()
            else:
                self.finished(tag)

        self.task(work, complete, self.failed)
        GLib.timeout_add(130, animate)

    def failed(self, message):
        self.clear()
        self.message.set_text(f"Setup stopped. {message}")
        if LOG.is_file():
            view = Gtk.TextView(editable=False, monospace=True)
            view.get_buffer().set_text(LOG.read_text(errors="replace")[-18000:])
            scroll = Gtk.ScrolledWindow(min_content_height=160)
            scroll.add(view)
            self.body.pack_start(scroll, True, True, 0)
            scroll.show_all()
        if executable(CURRENT):
            self.button("Open installed version", self.open_app, True)
        self.button("Back to setup", self.setup)

    def finished(self, tag):
        self.clear()
        self.message.set_text(f"NMRduino GUI {tag} is ready.")
        checks = []
        cleanup = Gtk.Expander(label="Remove older builds")
        old_list = Gtk.Box(orientation=Gtk.Orientation.VERTICAL, spacing=6, margin_top=8)
        cleanup.add(old_list)
        for folder in sorted(ROOT.glob("release-*")):
            if (folder.is_symlink() or not folder.is_dir() or folder == CURRENT.resolve()
                    or not executable(folder) or not (folder / "version").is_file()
                    or {p.name for p in folder.iterdir()} - {"nmrduino", "_config.ini", "version"}):
                continue
            check = Gtk.CheckButton(label=f"{read(folder / 'version')}  ·  {folder.name}")
            old_list.pack_start(check, False, False, 0)
            checks.append((check, folder))
        if checks:
            self.body.pack_start(cleanup, False, False, 0)
            remove = Gtk.Button(label="Move selected to Trash")
            remove.set_sensitive(False)
            old_list.pack_start(remove, False, False, 0)

            def trash(_):
                errors = []
                for check, folder in checks:
                    if check.get_active() and folder != CURRENT.resolve():
                        try:
                            Gio.File.new_for_path(str(folder)).trash(None)
                        except GLib.Error:
                            errors.append(folder.name)
                self.finished(tag)
                if errors:
                    self.message.set_text("Could not move these builds to Trash: " + ", ".join(errors))

            remove.connect("clicked", trash)
            for check, _ in checks:
                check.connect("toggled", lambda _: remove.set_sensitive(
                    any(item.get_active() for item, _ in checks)))
        if not self.app_opened and not self.start_app():
            self.button("Open NMRduino", self.open_app, True)
        if self.app_opened:
            self.launch_mode = False
            if not checks:
                self.destroy()
                return
        self.body.show_all()


def main():
    if os.geteuid() == 0:
        sys.exit("Run the launcher as your regular desktop user.")
    ROOT.mkdir(parents=True, exist_ok=True)
    with (ROOT / ".install.lock").open("w") as lock:
        try:
            fcntl.flock(lock, fcntl.LOCK_EX | fcntl.LOCK_NB)
        except BlockingIOError:
            return
        launch_mode = "--launch" in sys.argv
        if launch_mode and subprocess.run(["pgrep", "-u", str(os.getuid()), "-x", "nmrduino"],
                                         stdout=subprocess.DEVNULL).returncode == 0:
            return
        Launcher(launch_mode)
        Gtk.main()


if __name__ == "__main__":
    main()
