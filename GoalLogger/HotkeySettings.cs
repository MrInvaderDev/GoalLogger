namespace GoalLogger
{
    public class HotkeySettings
    {
        // fsModifiers as used by RegisterHotKey
        public uint Modifier { get; set; }
        // virtual-key code
        public int Key { get; set; }
    }

    public class AppSettings
    {
        public int WindowPosition { get; set; } = 6;
        // Overlay position and prompt preference
        // 0 = TopLeft, 1 = TopRight, 2 = BottomLeft, 3 = BottomRight
        public int OverlayPosition { get; set; } = 1;
        public bool OverlayDontAsk { get; set; } = false;

        // Global toggle (hide/show) hotkey
        public uint ToggleModifier { get; set; } = 0x0002; // Ctrl
        public int ToggleKey { get; set; } = 0x48; // 'H'

        // Position overlay hotkey
        public uint PositionModifier { get; set; } = 0x0002; // Ctrl
        public int PositionKey { get; set; } = 0x4C; // 'L'

        // Show hotkeys/settings hotkey
        public uint ShowSettingsModifier { get; set; } = 0x0000; // none
        public int ShowSettingsKey { get; set; } = 0x1B; // Escape

        // Opacity and close hotkeys
        public uint OpacityUpModifier { get; set; } = 0x0002; // Ctrl
        public int OpacityUpKey { get; set; } = 0xBB; // '+' (VK_OEM_PLUS)

        public uint OpacityDownModifier { get; set; } = 0x0002; // Ctrl
        public int OpacityDownKey { get; set; } = 0xBD; // '-' (VK_OEM_MINUS)

        public uint CloseModifier { get; set; } = 0x0002 | 0x0001; // Ctrl + Alt
        public int CloseKey { get; set; } = 0x58; // 'X'
    }
}
