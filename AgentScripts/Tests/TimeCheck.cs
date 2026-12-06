// 시간대 · 창문: 시각 → 시간대 계산, 방 조명(따뜻한 색·밝기), 창밖 풍경(넘어가기), 창문 5종 고르기, 저장 스냅샷, 꾸미기 창문 탭, 시간 표시,
// 어두워지면 저절로 켜지는 스탠드(페이드·하나씩·방을 데움), 방 점수
using System; using System.Collections.Generic; using System.Linq; using System.Threading.Tasks;
using UnityEngine; using UnityEngine.UIElements; using UnityEngine.Rendering.Universal; using SandFriends; using SandFriends.UI;
var log = new List<string>(); int pass = 0, fail = 0;
void Check(string name, bool ok, string detail = "") { if (ok) pass++; else fail++; log.Add($"{(ok ? "PASS" : "FAIL")} {name} {detail}"); }
async Task Frames(int n) { int t = Time.frameCount + n; await Wait.Until(() => Time.frameCount >= t); }
async Task Secs(float s) { float end = Time.realtimeSinceStartup + s; while (Time.realtimeSinceStartup < end) await Frames(1); }
await Wait.Until(() => Application.isPlaying && DayCycle.I && RoomTheme.I && Time.frameCount > 20);
await Frames(10);
var day = DayCycle.I; var theme = RoomTheme.I; var clock = GameClock.I; var fm = FurnitureManager.I; var grid = RoomGrid.I;
var ui = UnityEngine.Object.FindAnyObjectByType<HomeUIController>();
var cat = SaveSystem.I.furnitureCatalog;
var fint = FriendInteractions.I; bool fintAuto0 = fint && fint.autoStart;
if (fint) fint.autoStart = false;   // 스탠드를 친구가 켜러 가지 않게 (스탠드 켜기 장면은 InteractionCheck에서)
if (ui.OfflineOpen) ui.ClaimOffline();
ui.CloseConfirm(); ui.CloseDaily(); ui.CloseSettings();
float offset0 = clock.hourOffset;
var snap0 = theme.Snapshot();

// 시각을 hour로 옮기고 다시 그린다
void SetHour(float hour)
{
    var n = clock.Now;
    float now = n.Hour + n.Minute / 60f + n.Second / 3600f;
    clock.hourOffset += hour - now;
    day.Tick();
}
bool Near(Color a, Color b) => Mathf.Abs(a.r - b.r) < 0.01f && Mathf.Abs(a.g - b.g) < 0.01f && Mathf.Abs(a.b - b.b) < 0.01f;

// ---------- 1. 시각 → 시간대 (순수 계산) ----------
var st = day.phaseStart;
(DayPhase, DayPhase, float) E(float h) => DayCycle.Evaluate(h, st, 1f);
Check("starts 5/7/10.5/16.5/19", st.SequenceEqual(new[] { 5f, 7f, 10.5f, 16.5f, 19f }), string.Join(",", st));
Check("3:00 night", E(3f) == (DayPhase.Night, DayPhase.Night, 1f));
Check("6:00 dawn", E(6f) == (DayPhase.Dawn, DayPhase.Dawn, 1f));
Check("9:00 morning", E(9f) == (DayPhase.Morning, DayPhase.Morning, 1f));
Check("13:00 midday", E(13f) == (DayPhase.Midday, DayPhase.Midday, 1f));
Check("18:00 evening", E(18f) == (DayPhase.Evening, DayPhase.Evening, 1f));
Check("22:00 night", E(22f) == (DayPhase.Night, DayPhase.Night, 1f));
var m = E(5.5f);
Check("5:30 night→dawn halfway", m.Item1 == DayPhase.Night && m.Item2 == DayPhase.Dawn && Mathf.Abs(m.Item3 - 0.5f) < 0.01f, $"{m}");
var e = E(16.75f);
Check("16:45 midday→evening early", e.Item1 == DayPhase.Midday && e.Item2 == DayPhase.Evening && e.Item3 > 0f && e.Item3 < 0.5f, $"{e}");
Check("blend monotonic", E(19.1f).Item3 < E(19.5f).Item3 && E(19.5f).Item3 < E(19.9f).Item3);
Check("24 wraps to 0", E(24.5f) == E(0.5f));
Check("no blend when blendHours 0", DayCycle.Evaluate(5.2f, st, 0f) == (DayPhase.Dawn, DayPhase.Dawn, 1f));

// ---------- 2. 창문 데이터 ----------
var wins = theme.windows;
var winNames = new[] { "네모 십자 창", "살구빛 아치 창", "세이지 여닫이 창", "별빛 뾰족 창", "파란 둥근 창" };
Check("5 windows", wins != null && wins.Length == 5, $"{wins?.Length}");
Check("window names", wins.Select(w => w.displayName).SequenceEqual(winNames), string.Join(",", wins.Select(w => w.displayName)));
Check("frame + 5 glass each", wins.All(w => w.tile && w.glass != null && w.glass.Length == 5 && w.glass.All(g => g)));
Check("glass all distinct", wins.SelectMany(w => w.glass).Distinct().Count() == 25);
// 틀과 유리가 같은 캔버스 중심(=피벗)을 공유: 유리 경계가 틀 경계 안쪽
var misfit = wins.Where(w => w.glass.Any(g => g.bounds.min.x < w.tile.bounds.min.x - 0.05f || g.bounds.max.x > w.tile.bounds.max.x + 0.05f
    || g.bounds.min.y < w.tile.bounds.min.y - 0.05f || g.bounds.max.y > w.tile.bounds.max.y + 0.05f)).Select(w => w.id).ToList();
Check("glass inside frame", misfit.Count == 0, string.Join(",", misfit));
var sizes = wins.Select(w => w.tile.bounds.size).ToList();
Check("window size readable (~1–2.2 units)", sizes.All(s => s.x >= 0.95f && s.x <= 2.2f && s.y >= 1.0f && s.y <= 2.2f), string.Join(" ", sizes.Select(s => $"{s.x:0.00}x{s.y:0.00}")));
Check("views 5", day.views != null && day.views.Length == 5 && day.views.All(v => v));

// ---------- 3. 방에 그리기 · 조명 ----------
Check("frame renderer", day.frameRenderer && day.glassFrom && day.glassTo);
Check("glass behind frame", day.glassFrom.sortingOrder < day.glassTo.sortingOrder && day.glassTo.sortingOrder < day.frameRenderer.sortingOrder);
Check("glass unlit", day.glassFrom.sharedMaterial && day.glassFrom.sharedMaterial.name.Contains("Unlit") && day.glassTo.sharedMaterial.name.Contains("Unlit"), day.glassFrom.sharedMaterial?.name);
Light2D global = null;
foreach (var l in UnityEngine.Object.FindObjectsByType<Light2D>(FindObjectsInactive.Exclude)) if (l.lightType == Light2D.LightType.Global) global = l;
Check("global light found", global);
var hours = new[] { 6f, 9f, 13f, 18f, 22f };
for (int p = 0; p < 5; p++)
{
    SetHour(hours[p]);
    var ph = (DayPhase)p;
    var w = theme.CurrentWindow;
    Check($"{hours[p]}h phase {ph}", day.Phase == ph && day.Blend == 1f, $"{day.Phase} {day.Blend}");
    Check($"{ph} light color", Near(day.LightColor, day.lightColors[p]) && global && Near(global.color, day.RoomColor), $"{day.LightColor}");
    Check($"{ph} brightness", Mathf.Abs(day.Brightness - day.lightIntensity[p]) < 0.01f && Mathf.Abs(global.intensity - day.RoomBrightness) < 0.01f, $"{day.Brightness:0.00} {global.intensity:0.00}");
    Check($"{ph} glass sprite", day.glassFrom.sprite == w.glass[p] && day.glassFrom.enabled && !day.glassTo.enabled);
    Check($"{ph} view icon", day.PhaseView == day.views[p]);
    Check($"{ph} name", day.PhaseName == day.phaseNames[p]);
}
Check("night darker than midday", day.lightIntensity[4] * day.lightColors[4].grayscale < day.lightIntensity[2] * day.lightColors[2].grayscale - 0.3f);
Check("every phase warm (red >= blue)", day.lightColors.All(c => c.r >= c.b), string.Join(" ", day.lightColors.Select(c => $"{c.r:0.00}/{c.b:0.00}")));
Check("evening amber is the warmest", day.lightColors[3].r - day.lightColors[3].b >= day.lightColors.Max(c => c.r - c.b) - 0.001f);
Check("brightness: midday brightest, night darkest", day.lightIntensity[2] == day.lightIntensity.Max() && day.lightIntensity[4] == day.lightIntensity.Min());
Check("lamp level by darkness", day.LampLevelFor(1f) == 0f && day.LampLevelFor(day.lampOnBelow) == 0f
    && Mathf.Abs(day.LampLevelFor(day.lightIntensity.Min()) - day.lampMax) < 0.01f
    && day.LampLevelFor(0.8f) > day.lampMin && day.LampLevelFor(0.8f) < day.lampMax);
Check("lamps wanted at dawn/evening/night only", Enumerable.Range(0, 5).Select(i => day.LampLevelFor(day.lightIntensity[i]) > 0f).SequenceEqual(new[] { true, false, false, true, true }));

// 넘어가는 중: 이전 풍경 위에 새 풍경이 반투명
SetHour(19.5f);
var cw = theme.CurrentWindow;
Check("19:30 blending", day.FromPhase == DayPhase.Evening && day.Phase == DayPhase.Night && day.Blend > 0.3f && day.Blend < 0.7f, $"{day.FromPhase}->{day.Phase} {day.Blend:0.00}");
Check("blend: from glass = evening", day.glassFrom.sprite == cw.glass[3]);
Check("blend: to glass = night, half alpha", day.glassTo.enabled && day.glassTo.sprite == cw.glass[4] && Mathf.Abs(day.glassTo.color.a - day.Blend) < 0.01f, $"{day.glassTo.color.a:0.00}");
var mid = Color.Lerp(day.lightColors[3], day.lightColors[4], day.Blend);
Check("blend: light in between", Near(day.LightColor, mid));

// 시간대 바뀜 알림
var changes = new List<(DayPhase, DayPhase)>();
Action<DayPhase, DayPhase> onChange = (a, b2) => changes.Add((a, b2));
DayCycle.PhaseChanged += onChange;
SetHour(13f); SetHour(13.5f); SetHour(18f);
DayCycle.PhaseChanged -= onChange;
Check("PhaseChanged fires once per change", changes.Count == 2 && changes[0] == (DayPhase.Night, DayPhase.Midday) && changes[1] == (DayPhase.Midday, DayPhase.Evening), string.Join(",", changes));

// ---------- 4. 창문 고르기 · 점수 · 저장 ----------
SetHour(13f);
theme.SetWindow(0); await Frames(1);
float bonus0 = RoomScore.I.Current.themeBonus;
for (int i = 0; i < wins.Length; i++)
{
    theme.SetWindow(i);
    Check($"window {i} frame", day.frameRenderer.sprite == wins[i].tile && day.frameRenderer.enabled);
    Check($"window {i} glass", day.glassFrom.sprite == wins[i].glass[(int)DayPhase.Midday]);
}
await Frames(1);
Check("non-base window adds theme bonus", Mathf.Approximately(RoomScore.I.Current.themeBonus, bonus0 + RoomScore.I.balance.themeScoreBonus), $"{bonus0} -> {RoomScore.I.Current.themeBonus}");
var s = theme.Snapshot();
Check("snapshot has window", s.z == 4, $"{s}");
theme.SetWindow(1);
theme.Restore(s);
Check("restore window", theme.WindowIndex == 4 && day.frameRenderer.sprite == wins[4].tile);
theme.Restore(new Vector3Int(s.x, s.y, 99));
Check("restore clamps window", theme.WindowIndex >= 0 && theme.WindowIndex < wins.Length, $"{theme.WindowIndex}");

// ---------- 5. 꾸미기 창문 탭 ----------
theme.SetWindow(0);
ui.OpenDecorate(); await Frames(3);
ui.SetDecoTab(HomeUIController.DecoTab.Window); await Frames(3);
var root = ui.Root;
Check("window tab on", root.Q("tab-window").ClassListContains("deco-tab--on"));
var cards = Enumerable.Range(0, 5).Select(i => root.Q<Button>($"theme-window-{i}")).ToList();
Check("5 window cards", cards.All(c => c != null), string.Join(",", cards.Select(c => c != null)));
Check("card shows frame over glass", cards[2]?.Q(className: "theme-window-frame") != null);
using (var ev = NavigationSubmitEvent.GetPooled()) { ev.target = cards[3]; cards[3].SendEvent(ev); }
await Frames(2);
if (theme.WindowIndex != 3) ui.ChooseTheme(HomeUIController.DecoTab.Window, 3);
Check("choose window from card", theme.WindowIndex == 3 && day.frameRenderer.sprite == wins[3].tile, $"{theme.WindowIndex}");
ui.CancelDecorate(); await Frames(3);
Check("cancel restores window", theme.WindowIndex == 0, $"{theme.WindowIndex}");
ui.OpenDecorate(); await Frames(2);
ui.SetDecoTab(HomeUIController.DecoTab.Window); await Frames(2);
ui.ChooseTheme(HomeUIController.DecoTab.Window, 2);
ui.CompleteDecorate(); await Frames(3);
Check("complete keeps window", theme.WindowIndex == 2);

// ---------- 6. 시간 표시 ----------
SetHour(9.25f); await Frames(2);
await Wait.Until(() => root.Q<Label>("hud-time-value").text.StartsWith("아침"));
var tv = root.Q<Label>("hud-time-value").text;
Check("hud time text", tv == HomeUIController.TimeText() && tv.StartsWith("아침 9:1"), tv);
Check("hud time visible", !root.Q("hud-time").ClassListContains("hidden") && root.Q("hud-time").resolvedStyle.display == DisplayStyle.Flex);
Check("hud time icon = view", root.Q("hud-time-icon").resolvedStyle.backgroundImage.sprite == day.views[1]);
var hudRoom = root.Q("hud-room").worldBound; var hudTime = root.Q("hud-time").worldBound;
Check("hud time not overlapping room chip", !hudRoom.Overlaps(hudTime), $"{hudRoom} {hudTime}");

// ---------- 7. 밤 스탠드 불빛 ----------
var lampData = cat.First(f => f.id == "floor_lamp");
Check("lamps flagged", cat.Count(f => f.nightLight && !f.onWall) == 5 && cat.Count(f => f.nightLight && f.onWall) == 6 && lampData.nightLight, string.Join(",", cat.Where(f => f.nightLight).Select(f => f.id)));
Furniture lamp = null;
for (int y = grid.rows - 1; y >= 0 && !lamp; y--)
    for (int x = 0; x < grid.cols && !lamp; x++)
    {
        var pos = grid.Snap(lampData, grid.CellCenter(new Vector2Int(x, y)));
        if (grid.CanPlace(lampData, pos, null, out _)) lamp = fm.Place(lampData, pos);
    }
Check("lamp placed", lamp);
SetHour(13f);
var ll = day.LampOf(lamp);
Check("lamp light made", ll && ll.lightType == Light2D.LightType.Point);
Check("midday: lamp off", ll && !ll.enabled && day.LampLevel == 0f);
SetHour(8.5f);
Check("morning: lamp stays off", !ll.enabled && !day.IsLampOn(lamp));
SetHour(22f);
Check("dark: lamp switches on by itself (fading in)", day.IsLampOn(lamp) && ll.intensity < day.LampLevel, $"{ll.intensity:0.00}");
await Secs(day.lampStagger + day.lampFadeOn + 0.5f);
Check("night: lamp fully on", ll.enabled && Mathf.Abs(ll.intensity - day.lampMax) < 0.02f, $"{ll.intensity:0.00}");
Check("night: lamp warms the room", day.RoomColor.r - day.RoomColor.b > day.LightColor.r - day.LightColor.b + 0.01f && day.RoomBrightness > day.Brightness + 0.03f
    && global.intensity > day.lightIntensity[4] + 0.03f, $"{day.RoomColor} {day.RoomBrightness:0.00}");
Check("lamp light warm", ll.color.r > ll.color.g && ll.color.g > ll.color.b);
Check("lamp light near top of lamp", ll.transform.position.y > lamp.transform.position.y + 0.3f, $"{ll.transform.position.y - lamp.transform.position.y:0.00}");
Check("lamp lights sorting layers", ll.targetSortingLayers != null && ll.targetSortingLayers.Length > 0);
SetHour(18f); day.Tick(true);
Check("evening: lamp on, dimmer than night", ll.enabled && ll.intensity > 0f && ll.intensity < day.lampMax - 0.2f, $"{ll.intensity:0.00}");
SetHour(6f); day.Tick(true);
Check("dawn: lamp on, dim", ll.enabled && ll.intensity >= day.lampMin && ll.intensity < day.lampMax - 0.2f, $"{ll.intensity:0.00}");
SetHour(13f);
Check("bright again: lamp turns off (fading out)", !day.IsLampOn(lamp) && ll.enabled);
await Secs(day.lampFadeOff + 0.4f);
Check("midday: lamp off after fade, room back to daylight", !ll.enabled && Near(day.RoomColor, day.LightColor) && Mathf.Abs(day.RoomBrightness - day.Brightness) < 0.01f);
fm.Remove(lamp); SetHour(22f); await Frames(2);
Check("lamp light removed with lamp", !ll);

// 되돌리기
clock.hourOffset = offset0; theme.Restore(snap0); day.Tick();
if (fint) fint.autoStart = fintAuto0;
log.Add($"pass={pass} fail={fail}");
return string.Join("\n", log);
