// 프롤로그 저장 규칙 (저장 켠 상태): 새 게임만 재생, 도중에 끄면 다시, 건너뛰기도 완료+R1 저장, 옛 저장은 본 것으로
using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Threading.Tasks;
using UnityEngine; using UnityEngine.SceneManagement; using SandFriends;
var log = new List<string>(); int pass = 0, fail = 0;
void Check(string name, bool ok, string detail = "") { if (ok) pass++; else fail++; log.Add($"{(ok ? "PASS" : "FAIL")} {name} {detail}"); }
async Task Frames(int n) { int t = Time.frameCount + n; await Wait.Until(() => Time.frameCount >= t); }
async Task Secs(float s) { float end = Time.realtimeSinceStartup + s; while (Time.realtimeSinceStartup < end) await Frames(1); }
await Wait.Until(() => Application.isPlaying && PrologueController.I && SaveSystem.I && Time.frameCount > 20);
Check("saving enabled", !SaveSystem.Disabled);
string path = SaveSystem.I.FilePath;
async Task Reload(bool fromTitle)
{
    var old = PrologueController.I;
    PrologueController.FromTitle = fromTitle;
    SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    await Wait.Until(() => PrologueController.I && PrologueController.I != old && SaveSystem.I && Time.frameCount > 0);
    await Frames(5);
}
string Json() => File.Exists(path) ? File.ReadAllText(path) : "";

// 1. 저장 초기화(새 게임) → 프롤로그 재생, 그동안 파일을 쓰지 않음
var before = PrologueController.I;
SaveSystem.I.DeleteAndRestart();
await Wait.Until(() => PrologueController.I && PrologueController.I != before);
await Frames(5);
Check("new game plays prologue", PrologueController.Active);
Check("new game: no furniture", FurnitureManager.I.Placed.Count == 0 && UnityEngine.Object.FindObjectsByType<Furniture>(FindObjectsInactive.Include).Length == 0, $"{FurnitureManager.I.Placed.Count}");
Check("new game: no dust", DustManager.I.Count == 0 && UnityEngine.Object.FindObjectsByType<DustBunny>(FindObjectsInactive.Exclude).Length == 0);
var wallDecor = GameObject.Find("Wall_Decor");
var decorNames = wallDecor ? string.Join(",", Enumerable.Range(0, wallDecor.transform.childCount).Select(i => wallDecor.transform.GetChild(i).name)) : "";
Check("new game: no wall decor (window only)", decorNames == "" && GameObject.Find("Room_Window") && RoomTheme.I.WindowIndex == 0, decorNames);
Check("new game: no furniture owned", Inventory.I.Items.Sum(e => e.count) == 0, $"{Inventory.I.Items.Sum(e => e.count)}");
Check("no file at start", !File.Exists(path));
SaveSystem.I.MarkDirty(); bool saved = SaveSystem.I.Save();
await Secs(2.5f);
Check("no save during prologue", !saved && !File.Exists(path));

// 2. 도중에 끔 → 다음에 처음부터
await Reload(true);
Check("replays after quitting mid-way", PrologueController.Active && PrologueController.I.Elapsed < 1f);
Check("still no file", !File.Exists(path));

// 3. 건너뛰기 → 완료와 R1을 함께 저장
await Secs(1.5f);
PrologueController.I.Skip();
await Frames(3);
var j = Json();
Check("skip writes file", j.Length > 0);
Check("file prologueDone", j.Contains("\"prologueDone\":true"), j.Length > 0 ? j.Substring(Math.Max(0, j.Length - 120)) : "");
Check("file has R1", j.Contains("\"id\":\"R1\""));
Check("file version 2", j.Contains("\"version\":2"));
Check("file: empty room", j.Contains("\"furniture\":[]"));
Check("file: empty inventory", j.Contains("\"inventory\":[]"));

// 4. 다음 접속(타이틀에서 시작) → 바로 방
await Reload(true);
Check("no prologue after done", !PrologueController.Active && SaveSystem.I.PrologueDone);
Check("room stays empty on next visit", FurnitureManager.I.Placed.Count == 0, $"{FurnitureManager.I.Placed.Count}");
Check("still owns nothing", Inventory.I.Items.Sum(e => e.count) == 0, $"{Inventory.I.Items.Sum(e => e.count)}");
// 상점에서 방석과 책장을 사서 놓을 수 있다
var ui = UnityEngine.Object.FindAnyObjectByType<SandFriends.UI.HomeUIController>();
var cat = SaveSystem.I.furnitureCatalog;
var cushion = cat.First(f => f.id == "cushion"); var shelf = cat.First(f => f.id == "bookshelf");
Check("shop sells cushion & bookshelf", ui.catalog.Contains(cushion) && ui.catalog.Contains(shelf));
int sandNow = Wallet.I.Sand;
Check("can afford cushion at start", sandNow >= cushion.price, $"sand={sandNow} price={cushion.price}");
Check("buy cushion", ui.Buy(cushion) && Inventory.I.Count(cushion) == 1 && Wallet.I.Sand == sandNow - cushion.price);
Wallet.I.Add(shelf.price, "test");
Check("buy bookshelf", ui.Buy(shelf) && Inventory.I.Count(shelf) == 1);
ui.OpenDecorate(); await Frames(3);
ui.PlaceFromInventory(cushion); await Frames(3);
ui.CompleteDecorate(); await Frames(5);
Check("bought cushion placed", FurnitureManager.I.Placed.Any(f => f.data == cushion) && Inventory.I.Count(cushion) == 0, string.Join(",", FurnitureManager.I.Placed.Select(f => f.data.id)));
AlbumSystem.I.Poll();
Check("R2 after placing bought cushion", AlbumSystem.I.IsUnlocked("R2"));
Check("R1 restored", AlbumSystem.I.IsUnlocked("R1"));

// 5. 프롤로그 이전의 옛 저장(version 1) → 본 것으로
SaveSystem.I.Save();
File.WriteAllText(path, Json().Replace("\"version\":2", "\"version\":1").Replace("\"prologueDone\":true", "\"prologueDone\":false"));
await Reload(true);
Check("old save counts as seen", !PrologueController.Active && SaveSystem.I.PrologueDone);

// 6. 기록 없는 새 형식 저장 → 재생, 끝까지 보면 완료
SaveSystem.I.Save();
File.WriteAllText(path, Json().Replace("\"prologueDone\":true", "\"prologueDone\":false"));
await Reload(true);
Check("unfinished save replays", PrologueController.Active);
while (PrologueController.Active) await Secs(0.2f);
await Frames(3);
Check("full watch saves done", Json().Contains("\"prologueDone\":true"));

// 7. 타이틀을 거치지 않으면 재생하지 않음 (에디터에서 Home 바로 실행)
File.WriteAllText(path, Json().Replace("\"prologueDone\":true", "\"prologueDone\":false"));
await Reload(false);
Check("direct Home skips prologue", !PrologueController.Active);
return $"pass={pass} fail={fail}\n" + string.Join("\n", log);
