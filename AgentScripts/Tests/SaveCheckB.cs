// 저장 2단계: 다시 켠 뒤 그대로 돌아왔는지
using System; using System.IO; using System.Linq; using System.Threading.Tasks; using System.Collections.Generic; using UnityEngine; using SandFriends;
async Task Frames(int n) { int t = Time.frameCount + n; await Wait.Until(() => Time.frameCount >= t); }
var log = new List<string>(); int pass = 0, fail = 0;
void Check(string name, bool ok, string detail = "") { if (ok) pass++; else fail++; log.Add($"{(ok ? "PASS" : "FAIL")} {name} {detail}"); }
await Wait.Until(() => Application.isPlaying && SaveSystem.I && Time.frameCount > 5);
await Frames(5);
var e = JsonUtility.FromJson<SaveData>(File.ReadAllText("Temp/save_expect.json"));
var sv = SaveSystem.I;
CharacterController2D Ch(string id) => CharacterController2D.All.First(c => c.config.id == id);
Check("loaded", sv.HasLoaded);
Check("away 5h", sv.AwayHours > 4.9f && sv.AwayHours < 5.2f, $"{sv.AwayHours:F2}");
Check("sand", Wallet.I.Sand >= e.sand && Wallet.I.Sand < e.sand + 60, $"{Wallet.I.Sand} vs {e.sand}");
Check("inventory", e.inventory.All(x => Inventory.I.Items.Any(i => i.data.id == x.id && i.count == x.count)) && Inventory.I.Items.Count == e.inventory.Count,
    string.Join(",", Inventory.I.Items.Select(i => i.data.id + "x" + i.count)));
Check("gifts", e.gifts.All(x => GiftBag.I.Items.Any(i => i.gift.id == x.id && i.count == x.count)) && GiftBag.I.Items.Count == e.gifts.Count,
    string.Join(",", GiftBag.I.Items.Select(i => i.gift.id + "x" + i.count)));
var placed = FurnitureManager.I.Placed.ToList();
Check("furniture count", placed.Count == e.furniture.Count, $"{placed.Count} vs {e.furniture.Count}");
bool allMatch = e.furniture.All(p => placed.Any(f => f.instanceId == p.instanceId && f.data.id == p.id && f.Flipped == p.flipped
    && Mathf.Abs(f.transform.position.x - p.x) < 0.001f && Mathf.Abs(f.transform.position.y - p.y) < 0.001f));
Check("furniture placement+flip", allMatch);
Check("furniture on grid", placed.All(f => f.IsPlacedOnGrid));
Check("one flipped", placed.Any(f => f.Flipped));
Check("theme", RoomTheme.I.walls[RoomTheme.I.WallIndex].id == e.wall && RoomTheme.I.floors[RoomTheme.I.FloorIndex].id == e.floor && RoomTheme.I.WallIndex == 2 && RoomTheme.I.FloorIndex == 3);
int expectDust = Mathf.Min(DustManager.I.balance.dustMax, e.dust + DustManager.I.NewDustFor(5f));
Check("dust kept + new", DustManager.I.Count == expectDust, $"{DustManager.I.Count} vs {expectDust} (saved {e.dust})");
double minClock = e.gameSeconds + 4.9 * 3600 * GameClock.I.TimeScale;
Check("clock advanced", GameClock.I.GameSeconds >= minClock, $"{GameClock.I.GameSeconds:F0} >= {minClock:F0}");
var umong = Ch("Umong"); var mongzi = Ch("Mongzi");
var eu = e.characters.First(c => c.id == "Umong"); var em = e.characters.First(c => c.id == "Mongzi");
Check("affection", umong.State.affection == eu.state.affection && eu.state.affection >= 30, $"{umong.State.affection}");
Check("gift tastes", umong.State.knownGiftTastes.Contains("storybook"));
Check("discovered set", umong.State.discovered.Contains("TEST_DISC") && umong.State.discovered.Count == eu.discovered.Count);
Check("furniture uses", umong.State.furnitureUses.TryGetValue("TEST_F", out var n) && n == 3);
Check("cooldowns", umong.State.cooldowns.ContainsKey("TEST_CD"));
float needErr = 0; for (int i = 0; i < 4; i++) needErr = Mathf.Max(needErr, Mathf.Abs(mongzi.State.needs[i] - em.state.needs[i]));
Check("needs restored (not re-randomized)", needErr < 8f, $"{string.Join(",", mongzi.State.needs.Select(v => v.ToString("F0")))} vs {string.Join(",", em.state.needs.Select(v => v.ToString("F0")))}");
// 바뀌면 곧 저장
var before = File.GetLastWriteTimeUtc(sv.FilePath);
Wallet.I.TrySpend(1);
float until = Time.realtimeSinceStartup + 3f; while (File.GetLastWriteTimeUtc(sv.FilePath) == before && Time.realtimeSinceStartup < until) await Frames(5);
Check("spend triggers save", File.GetLastWriteTimeUtc(sv.FilePath) != before);
Check("backup written", File.Exists(sv.FilePath + ".bak"));
// 꾸미는 중 저장 → 방은 확정된 상태로
DecorateMode.I.Enter();
var f0 = FurnitureManager.I.Placed.First();
var keep = f0.transform.position;
f0.PickUp(); f0.PutDown(RoomGrid.I.NearestFreePoint(new Vector2(0f, -3.5f)));
sv.Save();
var mid = JsonUtility.FromJson<SaveData>(File.ReadAllText(sv.FilePath));
var mf = mid.furniture.First(p => p.instanceId == f0.instanceId);
Check("decorating saves committed room", Mathf.Abs(mf.x - keep.x) < 0.001f && Mathf.Abs(mf.y - keep.y) < 0.001f);
DecorateMode.I.Cancel();
// 다시 불러오기 (플레이 중 장면 재시작): 위치를 바로 확인하고, 5시간 비운 것처럼 해서 먼지 알림 확인
await Frames(3);
sv.Save();
var d2 = JsonUtility.FromJson<SaveData>(File.ReadAllText(sv.FilePath));
d2.savedUtcTicks = DateTime.UtcNow.AddHours(-5).Ticks;
File.WriteAllText(sv.FilePath, JsonUtility.ToJson(d2));
int announcedN = 0; Action<int, float> onA = (a, h) => announcedN = a; DustManager.Accumulated += onA;
var oldSv = sv;
UnityEngine.SceneManagement.SceneManager.LoadScene("Home");
await Wait.Until(() => SaveSystem.I && SaveSystem.I != oldSv);
await Frames(2);
foreach (var c in CharacterController2D.All)
{
    var ec = d2.characters.First(x => x.id == c.config.id);
    var want = RoomGrid.I.NearestFreePoint(new Vector2(ec.x, ec.y));   // 가구를 쓰던 자리면 옆 빈 칸
    if (ec.hasPosition) Check($"{c.config.id} position restored", Vector2.Distance(c.transform.position, want) < 0.05f && Vector2.Distance(want, new Vector2(ec.x, ec.y)) < 1.0f,
        $"{(Vector2)c.transform.position} vs ({ec.x:F2},{ec.y:F2})");
}
Check("reload furniture count", FurnitureManager.I.Placed.Count == d2.furniture.Count, $"{FurnitureManager.I.Placed.Count} vs {d2.furniture.Count}");
until = Time.realtimeSinceStartup + 4f; while (announcedN == 0 && Time.realtimeSinceStartup < until) await Frames(5);
DustManager.Accumulated -= onA;
Check("dust toast after away", announcedN == Mathf.Min(DustManager.I.balance.dustMax, d2.dust + 2) - d2.dust, $"{announcedN}");
return $"pass={pass} fail={fail}\n" + string.Join("\n", log);
