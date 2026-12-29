using System.Runtime.InteropServices;

namespace Moss.Windows;

internal sealed partial class PocketPanel
{
    // Delay a row toggle until mouse-up. Explorer receives the original
    // selection if the pointer crosses the system drag rectangle first.
    private sealed class PocketList(PocketPanel owner) : ListBox
    {
        private int pressed = -1;
        private bool copyPress;
        private Rectangle dragArea;
        private int hot = -1;
        internal int HotCopy = -1;

        internal int Current => SelectionMode == SelectionMode.One ? SelectedIndex :
            (int)SendMessageW(Handle, 0x019f, 0, 0); // LB_GETCARETINDEX

        internal bool OverCopy(int row, Point point)
        {
            if (row < 0 || row >= Items.Count || Items.Count < 2) return false;
            var r = GetItemRectangle(row);
            int size = owner.Px(34);
            return new Rectangle(r.Right - size - owner.Px(3), r.Top + (r.Height - size) / 2, size, size).Contains(point);
        }

        private void HoverRow(int row, bool overCopy)
        {
            if (row == hot && HotCopy == (overCopy ? row : -1)) return;
            int old = HotCopy;
            hot = row;
            HotCopy = overCopy ? row : -1;
            if (old >= 0 && old < Items.Count) Invalidate(GetItemRectangle(old));
            if (HotCopy >= 0) Invalidate(GetItemRectangle(HotCopy));
            owner.tips.SetToolTip(this, row < 0 ? null : overCopy ? "Copy this item" :
                ScreenshotCollector.IsTemporary(owner.paths[row]) ? "Temporary screenshot" : Preview(owner.paths[row]));
        }

        internal void Cancel()
        {
            pressed = -1;
            if (Capture) Capture = false;
            HoverRow(-1, false);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            HoverRow(-1, false);
            base.OnMouseLeave(e);
        }

        protected override void WndProc(ref Message m)
        {
            const int Down = 0x201, Up = 0x202, DoubleClick = 0x203, Move = 0x200;
            if (m.Msg is 0x215 or 0x1f) pressed = -1; // capture lost / cancel
            if (m.Msg is Down or DoubleClick or Up or Move && Items.Count > 0)
            {
                int packed = unchecked((int)m.LParam);
                Point p = new((short)packed, (short)(packed >> 16));
                int row = ClientRectangle.Contains(p) ? IndexFromPoint(p) : -1;
                bool copy = OverCopy(row, p);
                if (m.Msg is Down or DoubleClick && row >= 0)
                {
                    Focus();
                    pressed = row;
                    copyPress = copy;
                    dragArea = new Rectangle(p, new Size(1, 1));
                    var slop = SystemInformation.DragSize;
                    dragArea.Inflate(slop.Width / 2, slop.Height / 2);
                    Capture = true;
                    return;
                }
                if (m.Msg == Move)
                {
                    HoverRow(row, copy);
                    if (pressed >= 0 && !copyPress && !dragArea.Contains(p))
                    {
                        int source = pressed;
                        Cancel();
                        if (((int)m.WParam & 1) != 0) owner.DragFrom(source);
                        return;
                    }
                }
                if (m.Msg == Up && pressed >= 0)
                {
                    int down = pressed;
                    pressed = -1;
                    Capture = false;
                    if (row == down && copy == copyPress && row < Items.Count)
                    {
                        if (copy) owner.CopyRow(row);
                        else if (Items.Count > 1)
                        {
                            SetSelected(row, !GetSelected(row));
                            SendMessageW(Handle, 0x019e, row, 0); // LB_SETCARETINDEX
                        }
                    }
                    return;
                }
            }
            base.WndProc(ref m);
        }
    }

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern nint SendMessageW(nint hwnd, uint message, nint wParam, nint lParam);
}
