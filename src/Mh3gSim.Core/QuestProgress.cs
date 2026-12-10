using System.Text.Json.Serialization;

namespace Mh3gSim.Core;

[JsonConverter(typeof(JsonStringEnumConverter<QuestUnlock>))]
public enum QuestUnlock { None, Event, Arena, SandFestival }

/// <summary>同じ経路に書かれた条件はすべて必要。経路が複数あれば、どれか一つで入手できる。</summary>
public sealed record QuestRoute(int Village = 0, int Port = 0, QuestUnlock Special = QuestUnlock.None)
{
    public override string ToString()
    {
        var parts = new List<string>();
        if (Village > 0) parts.Add(QuestProgress.VillageName(Village));
        if (Port > 0) parts.Add(QuestProgress.PortName(Port));
        if (Special != QuestUnlock.None) parts.Add(QuestProgress.UnlockName(Special));
        return string.Join("＋", parts);
    }
}

public sealed record QuestProgress(int Village, int Port, bool Events = false, bool Arena = false, bool SandFestival = false)
{
    public bool Allows(QuestRoute route) =>
        Village >= route.Village && Port >= route.Port && (route.Special switch
        {
            QuestUnlock.None => true, QuestUnlock.Event => Events, QuestUnlock.Arena => Arena,
            QuestUnlock.SandFestival => SandFestival, _ => false,
        });

    public static string VillageName(int value) => value switch
    {
        0 => "村未進行", 10 => "村★9 双界の覇者クリア後", 11 => "村★9 英雄の証明クリア後", _ => $"村★{value}",
    };
    public static string PortName(int value) => value switch
    {
        0 => "港未進行", > 8 => $"港★8 HR{value}以上", _ => $"港★{value}",
    };
    public static string UnlockName(QuestUnlock unlock) => unlock switch
    {
        QuestUnlock.Event => "イベント", QuestUnlock.Arena => "闘技ピアス入手済み",
        QuestUnlock.SandFestival => "砂海の大遊宴！！解放済み", _ => "",
    };
    public override string ToString() => $"{VillageName(Village)} / {PortName(Port)}"
        + (Events ? " / イベントあり" : "") + (Arena ? " / 闘技ピアスあり" : "")
        + (SandFestival ? " / 砂海の大遊宴！！解放済み" : "");
}
