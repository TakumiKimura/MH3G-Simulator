using Mh3gSim.Core;

namespace Mh3gSim;

internal sealed class AdditionalSkillsForm : Form
{
    private readonly ListBox skillList = new() { Dock = DockStyle.Fill, IntegralHeight = false,
        DisplayMember = nameof(SkillRequirement.ActivationName), AccessibleName = "追加できるスキル" };
    private readonly TextBox details = new() { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true,
        WordWrap = false, ScrollBars = ScrollBars.Both, AccessibleName = "発動できる装備例" };
    private readonly Label status = new() { AutoSize = true, Anchor = AnchorStyles.Left };
    private readonly Button stop = new() { Text = "中止", AutoSize = true };

    public AdditionalSkillsForm(SkillSearcher searcher, SearchCondition condition, SearchResult basis, Charm charm)
    {
        Text = "この装備に追加できるスキル";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(930, 590);
        MinimumSize = new Size(620, 380);
        Font = new Font("Yu Gothic UI", 9.5f);
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(6) };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var caption = new Label { AutoSize = true, Dock = DockStyle.Fill,
            Text = $"選んだ装備のプラススキルを保ち、現在の防具条件で1系統ずつ試します。\r\n武器スロット　{condition.WeaponSlots}　　使用するお守り　{charm}" };
        layout.Controls.Add(caption);
        var split = new SplitContainer { Dock = DockStyle.Fill };
        split.Panel1.Controls.Add(skillList);
        split.Panel2.Controls.Add(details);
        layout.Controls.Add(split);
        var footer = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
        footer.Controls.AddRange([stop, status]);
        layout.Controls.Add(footer);
        Controls.Add(layout);

        var examples = new Dictionary<SkillRequirement, SearchResult>();
        skillList.SelectedIndexChanged += (_, _) =>
        {
            if (skillList.SelectedItem is not SkillRequirement skill) return;
            var example = examples[skill];
            var changes = basis.Armors.Zip(example.Armors)
                .Where(p => p.First.Id != p.Second.Id)
                .Select(p => $"{ArmorParts.Names[p.First.Part]}　{p.First.Name} → {p.Second.Name}").ToList();
            var armorText = changes.Count == 0 ? "防具はそのままで発動できます。" : string.Join(Environment.NewLine, changes);
            details.Text = $"{skill.ActivationName}（{skill.System}）　{basis.SkillTotals.GetValueOrDefault(skill.System)} → {example.SkillTotals[skill.System]} pt"
                + $"\r\n{armorText}\r\n\r\n" + ResultTextFormatter.FormatResult(example, condition.WeaponSlots);
        };

        CancellationTokenSource? running = null;
        stop.Click += (_, _) => { stop.Enabled = false; running?.Cancel(); };
        FormClosing += (_, _) => running?.Cancel();
        Shown += async (_, _) =>
        {
            split.SplitterDistance = split.ClientSize.Width / 4;
            using var source = new CancellationTokenSource();
            running = source;
            var checkedCount = 0;
            var incomplete = false;
            IProgress<AdditionalSkillCheck> progress = new Progress<AdditionalSkillCheck>(check =>
            {
                if (IsDisposed || Disposing) return;
                checkedCount++;
                incomplete |= check.TruncatedSolves > 0 && check.Example == null;
                if (check.Example != null)
                {
                    examples.Add(check.Skill, check.Example);
                    skillList.Items.Add(check.Skill);
                    if (skillList.SelectedIndex == -1) skillList.SelectedIndex = 0;
                }
                status.Text = $"{checkedCount} 系統を確認　候補 {examples.Count} 件";
            });
            status.Text = "候補を探しています…";
            try
            {
                await Task.Run(() =>
                {
                    foreach (var check in searcher.CheckAdditionalSkills(condition, basis, charm, source.Token))
                        progress.Report(check);
                }, source.Token);
                if (!IsDisposed) status.Text = $"確認完了　候補 {examples.Count} 件"
                    + (incomplete ? "（珠の探索を打ち切った候補があります）" : "");
            }
            catch (OperationCanceledException)
            {
                if (!IsDisposed) status.Text = $"中止しました　確認済みの候補 {examples.Count} 件";
            }
            catch (Exception exception)
            {
                if (!IsDisposed) status.Text = $"候補の検索に失敗しました　{exception.Message}";
            }
            finally
            {
                running = null;
                if (!IsDisposed) stop.Enabled = false;
            }
        };
    }
}
