namespace SpaceTranslate;

internal static class MemoryUi
{
    internal static void Open(IWin32Window owner, TranslationMemory memory, string context)
    {
        using var form = new Form { Text = "本地短句记忆与错误记录", Width = 900, Height = 580, StartPosition = FormStartPosition.CenterParent };
        var tabs = new TabControl { Dock = DockStyle.Fill };
        var phrases = new ListBox { Dock = DockStyle.Fill, HorizontalScrollbar = true };
        var errors = new ListBox { Dock = DockStyle.Fill, HorizontalScrollbar = true };
        var phrasePage = new TabPage("候选 / 已确认"); phrasePage.Controls.Add(phrases); tabs.TabPages.Add(phrasePage);
        var errorPage = new TabPage("用户标记的错误（仅本地）"); errorPage.Controls.Add(errors); tabs.TabPages.Add(errorPage);
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 95, Padding = new Padding(8) };
        var search = new TextBox { Dock = DockStyle.Top, PlaceholderText = "查找原文或译文", Margin = new Padding(8) };
        form.Controls.Add(tabs); form.Controls.Add(buttons);
        form.Controls.Add(search);
        string Info(MemoryItem item) => Languages.Names[item.Language] + (item.Context == context ? "" : " · 其他配置");
        void Reload()
        {
            bool Matches(MemoryItem item) => item.Source.Contains(search.Text, StringComparison.OrdinalIgnoreCase)
                || item.Target.Contains(search.Text, StringComparison.OrdinalIgnoreCase);
            phrases.BeginUpdate(); errors.BeginUpdate();
            phrases.Items.Clear(); errors.Items.Clear();
            foreach (var p in memory.Phrases.Reverse().Where(Matches)) phrases.Items.Add(new Row(p, $"{(p.Confirmed ? "已确认" : "待确认")} [{Info(p)}] {p.Source} → {p.Target}"));
            foreach (var p in memory.Errors.Reverse().Where(Matches)) errors.Items.Add(new Row(p, $"{p.Time:g} [{Info(p)}] {p.Source} → {p.Target}"));
            phrases.EndUpdate(); errors.EndUpdate();
            phrasePage.Text = $"短句 {phrases.Items.Count} 条 · 共确认 {memory.Phrases.Count(p => p.Confirmed)} 条";
            errorPage.Text = $"标错记录 {errors.Items.Count} 条";
        }
        search.TextChanged += (_, _) => Reload();
        MemoryItem? Selected() => ((tabs.SelectedIndex == 0 ? phrases : errors).SelectedItem as Row)?.Item;
        Button Add(string title, Action action)
        {
            var button = new Button { Text = title, AutoSize = true, Height = 32 };
            button.Click += (_, _) => { try { action(); Reload(); } catch (Exception e) { MessageBox.Show(form, e is InvalidDataException ? e.Message : "保存失败，原有记录保留，请检查文件权限。", "短句记忆"); } };
            buttons.Controls.Add(button);
            return button;
        }
        var edit = Add("查看 / 纠正 / 确认", () =>
        {
            if (Selected() is not { } item) return;
            using var editor = new Form { Text = $"确认译文 · {Info(item)}", Width = 700, Height = 420, StartPosition = FormStartPosition.CenterParent };
            var source = new TextBox { Text = item.Source, ReadOnly = true, Multiline = true, Dock = DockStyle.Top, Height = 130, ScrollBars = ScrollBars.Vertical };
            var target = new TextBox { Text = item.Target, Multiline = true, Dock = DockStyle.Fill, ScrollBars = ScrollBars.Vertical };
            var save = new Button { Text = "确认并保存为短句", Dock = DockStyle.Bottom, Height = 40 };
            save.Click += (_, _) =>
            {
                try { memory.Confirm(item, target.Text); editor.DialogResult = DialogResult.OK; }
                catch (Exception e) { MessageBox.Show(editor, e is InvalidDataException ? e.Message : "保存失败，请检查文件权限。", "短句记忆"); }
            };
            editor.Controls.Add(target); editor.Controls.Add(source); editor.Controls.Add(save);
            editor.ShowDialog(form);
        });
        phrases.DoubleClick += (_, _) => edit.PerformClick();
        errors.DoubleClick += (_, _) => edit.PerformClick();
        var reject = Add("标记错误并移除记忆", () => { if (tabs.SelectedIndex == 0 && Selected() is { } item) memory.Reject(item); });
        var remove = Add("删除所选短句", () => { if (tabs.SelectedIndex == 0 && Selected() is { } item) memory.Remove(item); });
        var undo = Add("撤销标错", () => { if (tabs.SelectedIndex == 1 && Selected() is { } item) memory.UndoRejection(item); });
        undo.Visible = false;
        tabs.SelectedIndexChanged += (_, _) => { undo.Visible = tabs.SelectedIndex == 1; reject.Visible = remove.Visible = !undo.Visible; };
        Add("清空全部记录", () => { if (MessageBox.Show(form, "清空全部短句和错误记录？", "确认", MessageBoxButtons.OKCancel) == DialogResult.OK) memory.Clear(); });
        buttons.Controls.Add(new Label { Text = "仅复用当前配置下已确认的整句。撤销标错会解除拦截，原译文仍需重新确认。", AutoSize = true });
        Reload(); form.ShowDialog(owner);
    }
    private sealed record Row(MemoryItem Item, string Label) { public override string ToString() => Label; }
}
