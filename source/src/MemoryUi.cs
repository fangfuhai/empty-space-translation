namespace SpaceTranslate;

internal static class MemoryUi
{
    internal static void Open(IWin32Window owner, TranslationMemory memory)
    {
        using var form = new Form { Text = "本地短句记忆与错误记录", Width = 900, Height = 580, StartPosition = FormStartPosition.CenterParent };
        var tabs = new TabControl { Dock = DockStyle.Fill };
        var phrases = new ListBox { Dock = DockStyle.Fill, HorizontalScrollbar = true };
        var errors = new ListBox { Dock = DockStyle.Fill, HorizontalScrollbar = true };
        var phrasePage = new TabPage("候选 / 已确认"); phrasePage.Controls.Add(phrases); tabs.TabPages.Add(phrasePage);
        var errorPage = new TabPage("用户标记的错误（仅本地）"); errorPage.Controls.Add(errors); tabs.TabPages.Add(errorPage);
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 85 };
        form.Controls.Add(tabs); form.Controls.Add(buttons);
        void Reload()
        {
            phrases.Items.Clear(); errors.Items.Clear();
            foreach (var p in memory.Phrases.Reverse()) phrases.Items.Add(new Row(p, $"{(p.Confirmed ? "已确认" : "待确认")} [{p.Language}] {p.Source} → {p.Target}"));
            foreach (var p in memory.Errors.Reverse()) errors.Items.Add(new Row(p, $"{p.Time:g} [{p.Language}] {p.Source} → {p.Target}"));
        }
        MemoryItem? Selected() => ((tabs.SelectedIndex == 0 ? phrases : errors).SelectedItem as Row)?.Item;
        void Add(string title, Action action)
        {
            var button = new Button { Text = title, AutoSize = true, Height = 32 };
            button.Click += (_, _) => { try { action(); Reload(); } catch (Exception e) { MessageBox.Show(form, e is InvalidDataException ? e.Message : "保存失败，原有记录保留，请检查文件权限。", "短句记忆"); } };
            buttons.Controls.Add(button);
        }
        Add("查看 / 纠正 / 确认", () =>
        {
            if (Selected() is not { } item) return;
            using var editor = new Form { Text = "确认译文后才会直接复用", Width = 700, Height = 420, StartPosition = FormStartPosition.CenterParent };
            var source = new TextBox { Text = item.Source, ReadOnly = true, Multiline = true, Dock = DockStyle.Top, Height = 130, ScrollBars = ScrollBars.Vertical };
            var target = new TextBox { Text = item.Target, Multiline = true, Dock = DockStyle.Fill, ScrollBars = ScrollBars.Vertical };
            var save = new Button { Text = "确认并保存为短句", Dock = DockStyle.Bottom, Height = 40, DialogResult = DialogResult.OK };
            editor.Controls.Add(target); editor.Controls.Add(source); editor.Controls.Add(save);
            if (editor.ShowDialog(form) == DialogResult.OK) memory.Confirm(item, target.Text);
        });
        Add("标记错误并移除记忆", () => { if (Selected() is { } item) memory.Reject(item); });
        Add("删除所选短句", () => { if (tabs.SelectedIndex == 0 && Selected() is { } item) memory.Remove(item); });
        Add("清空全部记录", () => { if (MessageBox.Show(form, "清空全部短句和错误记录？", "确认", MessageBoxButtons.OKCancel) == DialogResult.OK) memory.Clear(); });
        buttons.Controls.Add(new Label { Text = "仅已确认的完整短句直接复用。双退格保留正常删字行为；不自动上传错误记录。", AutoSize = true });
        Reload(); form.ShowDialog(owner);
    }
    private sealed record Row(MemoryItem Item, string Label) { public override string ToString() => Label; }
}
