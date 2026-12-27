// Offline regression tests. No global hook or hotkey is registered. The only
// edit handles below belong to hidden test controls on a dedicated STA.
using System;
using System.Drawing;
using System.Drawing.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using R = QuickZh.ArrowSequence.Result;

namespace QuickZh {
    internal static class Legacy {
        internal static int Run() {
            var suite = new Cases();
            suite.Shortcuts();
            suite.Arrows();
            suite.ControlsOnSta();
            suite.CropAndRecognize();
            return suite.Count;
        }

        // Call the local command handler directly, without sending input.
        private sealed class EscapeProbe : Sheet {
            internal EscapeProbe() : base("Test", 400, 250, Point.Empty) {}
            internal bool Cancel() {
                Message empty = new Message();
                return base.ProcessCmdKey(ref empty, Keys.Escape);
            }
        }

        private sealed class Cases {
            internal int Count { get; private set; }
            private void Check(bool ok, string label) {
                if (!ok) throw new InvalidOperationException("Legacy: " + label);
                Count++;
            }

            internal void Shortcuts() {
                const string capture = "Ctrl+Alt+Q", english = "Ctrl+Alt+Y";
                Check(Hotkeys.Supported(new Options { Capture = ArrowSequence.Capture, English = ArrowSequence.English }), "arrow pair");
                Check(Hotkeys.Supported(new Options { Capture = capture, English = english }), "letter pair");
                Check(!Hotkeys.Supported(new Options { Capture = capture, English = ArrowSequence.English }), "mixed shortcuts (English)");
                Check(!Hotkeys.Supported(new Options { Capture = ArrowSequence.Capture, English = english }), "mixed shortcuts (capture)");
                Check(!Hotkeys.Supported(new Options { Capture = english, English = english }), "duplicate action");
                Check(!Hotkeys.Supported(new Options { Capture = "Left", English = "Right" }), "plain arrows");
                uint mask, key;
                Check(Hotkeys.Parse(capture, out mask, out key) && mask == 0x4003 && key == 'Q', "legacy capture mask");
                Check(Hotkeys.Parse(english, out mask, out key) && mask == 0x4003 && key == 'Y', "legacy English mask");
                foreach (string s in new[] { "Ctrl+Shift+K", "Alt+Shift+K", "Ctrl+Alt+Shift+K" })
                    Check(Hotkeys.Parse(s, out mask, out key) && key == 'K' && (mask & 0x4000) != 0, "valid " + s);
                foreach (string s in new[] { null, "", "Ctrl+Q", "Ctrl+Alt", "Q", "Shift+Q", "Ctrl+Alt+1", "Ctrl+Alt+X+Y" })
                    Check(!Hotkeys.Parse(s, out mask, out key), "invalid " + (s ?? "(null)"));
            }

            internal void Arrows() {
                const int d = ArrowSequence.Down, l = ArrowSequence.Left, r = ArrowSequence.Right;
                var a = new ArrowSequence();
                Check(a.Idle && !a.Waiting, "initial state");
                Check(ArrowSequence.WindowMs == 250, "250 ms chord deadline");
                foreach (int side in new[] { l, r }) {
                    Check(a.Input(side, false, 1, true) == R.Pass && a.Input(side, false, 2, true) == R.Pass &&
                          a.Input(side, true, 3, true) == R.Pass && a.Idle, "plain side arrow " + side);
                    foreach (uint delay in new uint[] { 0, 80, 249 }) {
                        foreach (bool downUpFirst in new[] { false, true }) {
                            string name = "chord " + side + ", " + delay + "ms, down released first=" + downUpFirst;
                            uint at = 10 + delay;
                            Check(a.Input(d, false, 10, true) == R.Suppress && a.Waiting, name + " pending");
                            Check(a.Input(side, false, at, true) == (side == l ? R.Screenshot : R.ToEnglish) &&
                                  !a.Waiting && !a.Idle, name + " dispatch");
                            Check(a.Expire(at + 275, true) == R.Pass &&
                                  a.Input(side, false, at + 320, true) == R.Suppress &&
                                  a.Input(d, false, at + 325, true) == R.Suppress, name + " no second action");
                            Check(a.Input(downUpFirst ? d : side, true, at + 330, true) == R.Suppress && !a.Idle &&
                                  a.Input(downUpFirst ? side : d, true, at + 340, true) == R.Suppress && a.Idle,
                                  name + " release order");
                        }
                    }
                    // At the deadline ArrowListener expires the pending down key
                    // before passing the side key to the state machine.
                    Check(a.Input(d, false, 0, true) == R.Suppress && a.Expire(249, true) == R.Pass && a.Waiting &&
                          a.Expire(250, true) == R.HoldDown && a.Input(side, false, 250, true) == R.Pass &&
                          a.Input(side, true, 251, true) == R.Pass && a.Input(d, true, 260, true) == R.Pass && a.Idle,
                          "side at 250 ms navigates " + side);
                }
                Check(a.Input(d, false, 0, true) == R.Suppress && a.Input(d, true, 74, true) == R.TapDown &&
                      a.Expire(260, true) == R.Pass && a.Idle, "short down replay once");
                Check(a.Input(d, false, 0, true) == R.Suppress && a.Expire(250, true) == R.HoldDown &&
                      a.Expire(300, true) == R.Pass && a.Input(d, false, 400, true) == R.Pass &&
                      a.Input(r, false, 401, true) == R.Pass && a.Input(r, true, 431, true) == R.Pass &&
                      a.Input(d, true, 470, true) == R.Pass && a.Idle, "hold and late navigation");
                Check(a.Input(d, false, 0, true) == R.Suppress && a.Input(d, false, 220, true) == R.Suppress &&
                      a.Input(d, false, 251, true) == R.Pass && a.Expire(260, true) == R.Pass &&
                      a.Input(d, true, 281, true) == R.Pass && a.Idle, "typematic before timer");
                Check(a.Input(d, false, 0, false) == R.Pass && a.Input(l, false, 100, false) == R.Pass &&
                      a.Input(l, true, 110, false) == R.Pass && a.Input(d, true, 120, true) == R.Pass && a.Idle,
                      "modifier preserved");
                Check(a.Input(d, false, 10, true) == R.Suppress && a.Input(d, true, 30, false) == R.Suppress &&
                      a.Idle, "focus loss during tap");
                Check(a.Input(d, false, 10, true) == R.Suppress && a.Input(r, false, 20, false) == R.Pass &&
                      a.Input(r, true, 40, false) == R.Pass && a.Input(d, true, 50, true) == R.Suppress && a.Idle,
                      "focus loss before chord");
                Check(a.Input(d, false, 10, true) == R.Suppress && a.Expire(310, false) == R.Suppress &&
                      a.Input(d, true, 320, true) == R.Suppress && a.Idle, "focus loss before timer");
                Check(a.Input(d, false, 0xffffffd0, true) == R.Suppress && a.Age(0x30) == 96 &&
                      a.Input(l, false, 0x30, true) == R.Screenshot && a.Input(r, false, 0x40, true) == R.Suppress &&
                      a.Input(d, true, 0x55, true) == R.Suppress && a.Input(r, true, 0x56, true) == R.Suppress &&
                      a.Input(l, true, 0x57, true) == R.Suppress && a.Idle, "tick wrap and three arrows");
                Check(a.Input(0x26, false, 1, true) == R.Pass && a.Input(0x41, false, 2, true) == R.Pass &&
                      a.Idle, "unrelated keys");
                int actions = 0, taps = 0;
                for (uint i = 0; i < 10000; i++) {
                    int side = i % 2 == 0 ? r : l;
                    uint start = i * 500;
                    if (a.Input(d, false, start, true) != R.Suppress)
                        throw new InvalidOperationException("Legacy: unexpected down at " + i);
                    if (i % 3 == 0) {
                        if (a.Input(d, true, start + 100, true) == R.TapDown) taps++;
                    } else {
                        if (a.Input(side, false, start + 115, true) == (side == r ? R.ToEnglish : R.Screenshot)) actions++;
                        a.Input(side, true, start + 120, true);
                        a.Input(d, true, start + 121, true);
                    }
                    if (!a.Idle) throw new InvalidOperationException("Legacy: residual state at " + i);
                }
                Check(actions == 6666 && taps == 3334 && a.Idle, "10000 virtual sequences");
            }

            internal void ControlsOnSta() {
                Exception failure = null;
                var thread = new Thread(delegate() {
                    try {
                        int events = 0;
                        var listener = new ArrowListener((action, window, field) => events++);
                        using (listener) Check(!listener.Active, "listener must start inactive");
                        Check(!listener.Active && events == 0, "exit before Start");
                        var keys = new Hotkeys();
                        using (keys) {
                            keys.Trigger += action => events++;
                            keys.Clear();
                            Check(!keys.Q && !keys.Y && !keys.ArrowMode && !keys.Listening, "clear before Bind");
                        }
                        Check(keys.Handle == IntPtr.Zero && events == 0, "dispatcher closed without events");
                        using (var sheet = new EscapeProbe())
                            Check(!sheet.Visible && sheet.Cancel() && sheet.IsDisposed, "Escape closes sheet");

                        using (var plain = new TextBox()) TestEditor(plain);
                        using (var rich = new RichTextBox()) TestEditor(rich);
                        using (var password = new TextBox { Visible = false, Text = "dummy", PasswordChar = '*' })
                            Check(Editor.NativeRead(password.Handle) == null, "password field");
                        using (var limited = new TextBox { Visible = false, Text = "短句", MaxLength = 5 }) {
                            limited.Select(0, 0);
                            var draft = Editor.NativeRead(limited.Handle);
                            Check(draft != null && !Editor.NativeApply(limited.Handle, draft, "too long", () => true) &&
                                  limited.Text == "短句", "editor length limit");
                        }
                    } catch (Exception ex) { failure = ex; }
                });
                thread.IsBackground = true;
                thread.SetApartmentState(ApartmentState.STA);
                thread.Start();
                if (!thread.Join(20000)) throw new TimeoutException("Legacy: hidden controls timed out");
                if (failure != null) throw new InvalidOperationException("Legacy: hidden controls", failure);
            }

            private void TestEditor(TextBoxBase box) {
                string kind = box.GetType().Name + " ";
                box.Visible = false;
                box.Multiline = true;
                IntPtr handle = box.Handle;
                Check(new Focus { ClassName = Native.Class(handle) }.IsEdit, kind + "recognized");
                Check(Editor.NativeRead(handle) == null, kind + "empty");
                box.Text = "你好，世界！\r\n谢谢你的帮助。";
                string original = box.Text;
                box.Select(0, 0);
                var draft = Editor.NativeRead(handle);
                Check(draft != null && !draft.Selected && Draft.Normalize(draft.Text) == Draft.Normalize(original),
                      kind + "full draft");
                // Exercise the low-level edit primitive after simulated full-field consent.
                const string replacement = "Hello, world!\r\nThanks for your help.";
                Check(Editor.NativeApply(handle, draft, replacement, () => true) &&
                      Draft.Normalize(box.Text) == Draft.Normalize(replacement), kind + "whole replacement");
                box.Undo();
                Check(box.Text == original, kind + "whole undo");

                box.Select(original.IndexOf("谢谢", StringComparison.Ordinal), 2);
                draft = Editor.NativeRead(handle);
                Check(draft != null && draft.Selected && draft.Text == "谢谢", kind + "second line");
                Check(Editor.NativeApply(handle, draft, "Thanks", () => true) &&
                      box.Text == original.Replace("谢谢", "Thanks"), kind + "partial replacement");
                box.Undo();
                Check(box.Text == original, kind + "partial undo");

                box.Select(0, 0);
                draft = Editor.NativeRead(handle);
                Check(!Editor.NativeApply(handle, draft, "wrong", () => false) &&
                      box.Text == original && box.SelectionLength == 0, kind + "lost focus");
                box.AppendText(" NEW");
                string changed = box.Text;
                box.Select(0, 0);
                Check(!Editor.NativeApply(handle, draft, "wrong", () => true) && box.Text == changed,
                      kind + "changed text retained");

                box.Text = "重复 重复";
                box.Select(0, 2);
                draft = Editor.NativeRead(handle);
                box.Select(3, 2);
                Check(draft.Selected && !Editor.NativeApply(handle, draft, "wrong", () => true) &&
                      box.Text == "重复 重复" && box.SelectionStart == 3 && box.SelectionLength == 2,
                      kind + "moved identical selection");
                box.ReadOnly = true;
                Check(Editor.NativeRead(box.Handle) == null, kind + "read-only");
                box.ReadOnly = false;
                box.Enabled = false;
                Check(Editor.NativeRead(box.Handle) == null, kind + "disabled");
            }

            internal void CropAndRecognize() {
                using (var screen = new Bitmap(850, 310))
                using (var font = new Font("Segoe UI", 19.3333f, FontStyle.Regular, GraphicsUnit.Pixel)) {
                    var start = new Point(32, 83);
                    var end = new Point(500, 180);
                    var area = Snip.MakeArea(end, start, screen.Size);
                    Check(area == new Rectangle(32, 83, 468, 97) && Snip.MakeArea(start, end, screen.Size) == area,
                          "reverse and forward selection");
                    Check(Snip.MakeArea(new Point(-8, -2), new Point(901, 325), screen.Size) ==
                          new Rectangle(Point.Empty, screen.Size), "clamp to bitmap");
                    Check(Snip.Extract(screen, new Rectangle(0, 0, 4, 20)) == null &&
                          Snip.Extract(screen, new Rectangle(0, 0, 20, 4)) == null, "discard narrow crop");
                    using (var small = Snip.Extract(screen, new Rectangle(0, 0, 5, 5)))
                        Check(small != null && small.Size == new Size(5, 5), "minimum crop");
                    foreach (bool dark in new[] { false, true }) {
                        using (var g = Graphics.FromImage(screen)) {
                            g.Clear(dark ? Color.FromArgb(26, 27, 34) : Color.White);
                            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                            var ink = dark ? Brushes.White : Brushes.Black;
                            g.DrawString("Do not include this line.", font, ink, 10, 5);
                            g.DrawString("Please save your changes before", font, ink, 40, 100);
                            g.DrawString("closing this window.", font, ink, 40, 133);
                        }
                        using (var piece = Snip.Extract(screen, area)) {
                            Check(piece.Size == area.Size, "crop size, dark=" + dark);
                            string text = Task.Run(() => ReadScreen.Recognize(piece)).GetAwaiter().GetResult();
                            Check(Regex.Replace(text, @"\s+", " ").Trim() ==
                                  "Please save your changes before closing this window.", "offline OCR, dark=" + dark);
                        }
                    }
                    using (var g = Graphics.FromImage(screen)) g.Clear(Color.White);
                    Check(String.IsNullOrWhiteSpace(Task.Run(() => ReadScreen.Recognize(screen)).GetAwaiter().GetResult()),
                          "blank image");
                }
            }
        }
    }
}
