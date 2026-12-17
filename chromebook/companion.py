"""Aether HUD companion window for the ChromeOS Linux environment."""
import argparse
import json
import os
from datetime import datetime, timezone
from pathlib import Path
import sys
from tempfile import TemporaryDirectory
import time
from zipfile import ZipFile

from session import Reader
from activity import Activity


def load_renderer():
    with ZipFile(Path(sys.argv[0]).resolve()) as archive:
        html = archive.read("index.html").decode("utf-8")
        html = html.replace("default-src 'self'",
                            "default-src 'none'; script-src 'unsafe-inline'")
        for name in ("logo.js", "globe.js", "draw.js"):
            source = archive.read(name).decode("utf-8")
            tag = f'<script src="{name}"></script>'
            if tag not in html:
                raise ValueError(f"Missing renderer script tag for {name}")
            source = source.replace("</script", r"<\/script")
            html = html.replace(tag, f"<script>{source}</script>", 1)
    return html


def check():
    assert "function receive(" in load_renderer()
    with TemporaryDirectory() as folder:
        reader = Reader()
        reader.root = Path(folder)
        log = reader.root / "rollout-preview.jsonl"
        for event, expected in (("task_started", "ACTIVE"), ("task_complete", "DONE")):
            with log.open("a", encoding="utf-8") as stream:
                record = {"timestamp": datetime.now(timezone.utc).isoformat(),
                          "payload": {"type": event}}
                stream.write(json.dumps(record) + "\n")
            assert reader.read() == expected
    print("Chromebook package, renderer and session transitions PASS")


def run(demo):
    try:
        import gi
        gi.require_version("Gtk", "3.0")
        gi.require_version("WebKit2", "4.1")
        from gi.repository import Gdk, GLib, Gtk, WebKit2
    except (ImportError, ValueError):
        raise SystemExit("Install the GTK and WebKitGTK packages listed in the README, "
                         "then run the app with /usr/bin/python3.")

    window = Gtk.Window(title="Aether HUD · Demo" if demo else "Aether HUD")
    window.set_default_size(320, 344)
    config=Path(os.getenv("XDG_CONFIG_HOME",Path.home()/".config"))/"aether"
    activity=Activity(config/"recent-activity.tsv")
    activity_dialog=None
    header=Gtk.HeaderBar(title=window.get_title(),show_close_button=True)
    button=Gtk.Button(label="Activity")
    button.set_sensitive(not demo)
    def open_activity(_button):
        nonlocal activity_dialog
        if activity_dialog:
            activity_dialog.present()
        else:
            activity_dialog=activity.show(window)
            activity_dialog.connect("destroy",closed_activity)
    def closed_activity(_dialog):
        nonlocal activity_dialog
        activity_dialog=None
    button.connect("clicked",open_activity)
    header.pack_end(button)
    window.set_titlebar(header)
    window.connect("destroy", Gtk.main_quit)

    frame = Gtk.AspectFrame(xalign=0.5, yalign=0.5, ratio=320 / 344, obey_child=False)
    frame.set_shadow_type(Gtk.ShadowType.NONE)
    window.add(frame)
    view = WebKit2.WebView()
    view.set_background_color(Gdk.RGBA(0.025, 0.042, 0.065, 1))
    view.get_settings().set_enable_webgl(False)
    frame.add(view)

    reader = Reader()
    last = None
    started = time.monotonic()
    timer_id = None
    demo_states = ("IDLE", "ACTIVE", "WORKING", "CODING", "RUNNING", "DONE")

    def push(payload):
        source = "receive(" + json.dumps(payload) + "); void 0;"
        view.evaluate_javascript(source, -1, None, None, None, None, None)

    def update():
        nonlocal last
        if demo:
            state, context = demo_states[int((time.monotonic() - started) / 3)
                                        % len(demo_states)], -1
        else:
            try:
                state, context = reader.read(), reader.left
            except OSError:
                state, context = "OFFLINE", -1
        if not demo:activity.record(state)
        if last != (state, context):
            last = state, context
            push({"status": state, "context": context,
                  "opts": {"globe": False, "label": True, "context": True}})
        return GLib.SOURCE_CONTINUE

    def loaded(_view, event):
        nonlocal timer_id, last
        if event == WebKit2.LoadEvent.FINISHED:
            last = None
            push({"launch": True})
            update()
            if timer_id is None:
                timer_id = GLib.timeout_add(400, update)

    view.connect("load-changed", loaded)
    view.load_html(load_renderer(), None)
    window.show_all()
    try:
        Gtk.main()
    finally:
        if timer_id is not None:
            GLib.source_remove(timer_id)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument("--demo", action="store_true", help="cycle through sample states")
    mode.add_argument("--check", action="store_true", help="test without a graphical session")
    args = parser.parse_args()
    if args.check:
        check()
    else:
        run(args.demo)


if __name__ == "__main__":
    main()
