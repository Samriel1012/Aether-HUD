"""Local, bounded history of HUD state changes."""

from datetime import datetime, timezone
from pathlib import Path
from tempfile import NamedTemporaryFile
import os

LABELS = {
    "IDLE": "Idle", "ACTIVE": "Thinking", "WORKING": "Working",
    "CODING": "Coding", "RUNNING": "Running", "INPUT": "Waiting for input",
    "DONE": "Job completed", "ERROR": "Error", "OFFLINE": "Offline",
}
LIMIT = 50


class Activity:
    def __init__(self, path):
        self.path = Path(path)
        self.entries = []
        self.last = "IDLE"
        try:
            if self.path.stat().st_size <= 8192:
                for line in self.path.read_text(encoding="utf-8").splitlines():
                    when, sep, state = line.partition("\t")
                    if sep and state in LABELS:
                        try:
                            stamp = datetime.fromisoformat(when)
                        except ValueError:
                            continue
                        if stamp.tzinfo:
                            self.entries.append((stamp, state))
            self.entries = self.entries[-LIMIT:]
        except (OSError, UnicodeError):
            pass

    def record(self, state):
        if state == self.last or state not in LABELS:
            return
        self.last = state
        self.entries.append((datetime.now(timezone.utc), state))
        self.entries = self.entries[-LIMIT:]
        try:
            self.save()
        except OSError:
            pass

    def save(self):
        self.path.parent.mkdir(parents=True, exist_ok=True)
        temp = None
        try:
            with NamedTemporaryFile(mode="w", encoding="utf-8", dir=self.path.parent,
                                    delete=False) as stream:
                temp = Path(stream.name)
                for stamp, state in self.entries:
                    stream.write(f"{stamp.isoformat()}\t{state}\n")
            os.replace(temp, self.path)
        finally:
            if temp:
                temp.unlink(missing_ok=True)

    def clear(self):
        previous = self.entries
        self.entries = []
        try:
            self.save()
        except OSError:
            self.entries = previous
            raise

    def show(self, parent=None):
        from gi.repository import GLib, Gtk

        dialog = Gtk.Dialog(title="Aether HUD · Recent activity", transient_for=parent)
        dialog.set_default_size(410, 335)
        dialog.add_button("Clear history", 1)
        dialog.add_button("Close", Gtk.ResponseType.CLOSE)
        model = Gtk.ListStore(str, str)
        view = Gtk.TreeView(model=model)
        for index, title in enumerate(("Local time", "State")):
            view.append_column(Gtk.TreeViewColumn(title, Gtk.CellRendererText(), text=index))
        scroll = Gtk.ScrolledWindow()
        scroll.add(view)
        dialog.get_content_area().pack_start(scroll, True, True, 0)
        snapshot = None

        def refresh():
            nonlocal snapshot
            if snapshot == self.entries:
                return True
            snapshot = list(self.entries)
            model.clear()
            for stamp, state in reversed(snapshot):
                model.append((stamp.astimezone().strftime("%Y-%m-%d %H:%M"), LABELS[state]))
            if not snapshot:
                model.append(("", "No activity recorded"))
            dialog.set_response_sensitive(1, bool(snapshot))
            return True

        def respond(_dialog, response):
            if response != 1:
                dialog.destroy()
                return
            confirm = Gtk.MessageDialog(transient_for=dialog, buttons=Gtk.ButtonsType.YES_NO,
                                        message_type=Gtk.MessageType.QUESTION,
                                        text="Clear the activity history on this computer?")
            accepted = confirm.run() == Gtk.ResponseType.YES
            confirm.destroy()
            if accepted:
                try:
                    self.clear()
                except OSError as exc:
                    error = Gtk.MessageDialog(transient_for=dialog, buttons=Gtk.ButtonsType.OK,
                                              message_type=Gtk.MessageType.ERROR, text=str(exc))
                    error.run()
                    error.destroy()
                refresh()

        source = GLib.timeout_add(500, refresh)
        dialog.connect("destroy", lambda *_: GLib.source_remove(source))
        dialog.connect("response", respond)
        refresh()
        dialog.show_all()
        return dialog
