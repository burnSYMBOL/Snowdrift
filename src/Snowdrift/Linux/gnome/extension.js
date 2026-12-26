// Writes the places of the windows, front to back, to a private file in memory while Snowdrift runs. Nothing else.
import GLib from 'gi://GLib';
import Meta from 'gi://Meta';
import {Extension} from 'resource:///org/gnome/shell/extensions/extension.js';

export default class SnowdriftHelper extends Extension {
    enable() {
        const dir = GLib.get_user_runtime_dir();
        this._flag = GLib.build_filenamev([dir, 'snowdrift-on']);
        this._file = GLib.build_filenamev([dir, 'snowdrift-windows']);
        this._last = '';
        this._grabs = [
            global.display.connect('grab-op-begin', () => this._tick(16)), // follow a dragged window closely
            global.display.connect('grab-op-end', () => this._tick(250)),
        ];
        this._tick(250);
    }

    disable() {
        for (const id of this._grabs ?? [])
            global.display.disconnect(id);
        this._grabs = null;
        if (this._timer)
            GLib.source_remove(this._timer);
        this._timer = 0;
        GLib.unlink(this._file);
        this._last = '';
    }

    _tick(ms) {
        if (this._timer)
            GLib.source_remove(this._timer);
        this._timer = GLib.timeout_add(GLib.PRIORITY_DEFAULT, ms, () => {
            this._write();
            return GLib.SOURCE_CONTINUE;
        });
    }

    _write() {
        if (!GLib.file_test(this._flag, GLib.FileTest.EXISTS)) {
            this._last = '';
            return;
        }
        const space = global.workspace_manager.get_active_workspace();
        // Ubuntu's desktop icons are a window too, and older versions don't mark it as the desktop.
        const icons = w => w.customJS_ding || (w.get_title() ?? '').startsWith('Desktop Icons');
        const skip = [Meta.WindowType.DESKTOP, Meta.WindowType.DOCK];
        const plain = [Meta.WindowType.NORMAL, Meta.WindowType.DIALOG, Meta.WindowType.MODAL_DIALOG];
        const lines = [`size ${global.screen_width} ${global.screen_height}`];
        for (const actor of global.get_window_actors().reverse()) {
            const w = actor.meta_window;
            if (!w || w.minimized || w.is_override_redirect() || skip.includes(w.get_window_type()) || !w.located_on_workspace(space) || icons(w))
                continue;
            const r = w.get_frame_rect();
            const real = plain.includes(w.get_window_type()) && r.width >= 220 && r.height >= 120;
            lines.push(`${w.get_id()} ${r.x} ${r.y} ${r.width} ${r.height} ${w.is_fullscreen() ? 1 : 0} ${real ? 1 : 0}`);
        }
        const text = lines.join('\n');
        if (text === this._last && GLib.file_test(this._file, GLib.FileTest.EXISTS))
            return;
        try {
            GLib.file_set_contents(this._file, text);
            this._last = text;
        } catch (e) {
            console.warn(`Snowdrift helper: ${e.message}`);
        }
    }
}
