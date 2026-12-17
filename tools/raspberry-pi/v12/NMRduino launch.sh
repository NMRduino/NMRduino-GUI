#!/bin/sh
folder=$(dirname -- "$(realpath -- "$0")")
if ! /usr/bin/python3 -c 'import gi; gi.require_version("Gtk", "3.0"); from gi.repository import Gtk' 2>/dev/null; then
    message='Install python3-gi and gir1.2-gtk-3.0 using Add / Remove Software, then reopen NMRduino launch.sh.'
    if command -v zenity >/dev/null; then zenity --error --text="$message"
    elif command -v xmessage >/dev/null; then xmessage -center "$message"
    else printf '%s\n' "$message" >&2; fi
    exit 1
fi
GTK_THEME=Adwaita:dark exec /usr/bin/python3 "$folder/launcher.py" "$@"
