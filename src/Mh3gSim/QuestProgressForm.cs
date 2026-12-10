using Mh3gSim.Core;

namespace Mh3gSim;

internal sealed class QuestProgressForm : Form
{
    public QuestProgress? Selection { get; private set; }

    public QuestProgressForm(QuestProgress? current)
    {
        Text = "村・港の進行度";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        var layout = new TableLayoutPanel { AutoSize = true, ColumnCount = 1, Padding = new Padding(12) };
        Controls.Add(layout);
        layout.Controls.Add(new Label { Text = "素材を集められる段階を選んでください。片方だけでも検索できます。", AutoSize = true });

        int[] ports = [0, 1, 2, 3, 4, 5, 6, 7, 8, 40, 70];
        ComboBox RankBox(string label, IEnumerable<string> names, int index)
        {
            var box = new ComboBox { AccessibleName = label, DropDownStyle = ComboBoxStyle.DropDownList, Width = 255 };
            box.Items.AddRange([.. names]);
            box.SelectedIndex = index;
            var row = new FlowLayoutPanel { AutoSize = true };
            row.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left });
            row.Controls.Add(box);
            layout.Controls.Add(row);
            return box;
        }
        var village = RankBox("村", Enumerable.Range(0, 12).Select(QuestProgress.VillageName), current?.Village ?? 1);
        var port = RankBox("港", ports.Select(QuestProgress.PortName), Array.IndexOf(ports, current?.Port ?? 0));
        CheckBox Option(string text, bool enabled)
        {
            var box = new CheckBox { Text = text, Checked = enabled, AutoSize = true };
            layout.Controls.Add(box);
            return box;
        }
        var events = Option("配信イベントクエストを利用する", current?.Events == true);
        var arena = Option("闘技大会のピアスを入手済み", current?.Arena == true);
        var festival = Option("港★8「砂海の大遊宴！！」を解放済み", current?.SandFestival == true);

        var actions = new FlowLayoutPanel { AutoSize = true };
        var apply = new Button { Text = "適用", AutoSize = true, DialogResult = DialogResult.OK };
        var clear = new Button { Text = "制限を解除", AutoSize = true, DialogResult = DialogResult.OK };
        var cancel = new Button { Text = "キャンセル", AutoSize = true, DialogResult = DialogResult.Cancel };
        actions.Controls.AddRange([apply, clear, cancel]);
        layout.Controls.Add(actions);
        AcceptButton = apply;
        CancelButton = cancel;
        void UpdateOptions()
        {
            var rank = ports[port.SelectedIndex];
            events.Enabled = rank > 0;
            arena.Enabled = rank >= 7;
            festival.Enabled = rank >= 8;
            apply.Enabled = village.SelectedIndex > 0 || rank > 0;
        }
        village.SelectedIndexChanged += (_, _) => UpdateOptions();
        port.SelectedIndexChanged += (_, _) => UpdateOptions();
        UpdateOptions();
        apply.Click += (_, _) => Selection = new QuestProgress(village.SelectedIndex, ports[port.SelectedIndex],
            events.Enabled && events.Checked, arena.Enabled && arena.Checked, festival.Enabled && festival.Checked);
    }
}
