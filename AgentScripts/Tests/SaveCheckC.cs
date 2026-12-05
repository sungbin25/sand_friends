// 저장 3단계: 본 파일이 깨졌을 때 백업에서 불러온다 + 초기화
using System.IO; using System.Linq; using System.Threading.Tasks; using System.Collections.Generic; using UnityEngine; using SandFriends;
async Task Frames(int n) { int t = Time.frameCount + n; await Wait.Until(() => Time.frameCount >= t); }
var log = new List<string>(); int pass = 0, fail = 0;
void Check(string name, bool ok, string detail = "") { if (ok) pass++; else fail++; log.Add($"{(ok ? "PASS" : "FAIL")} {name} {detail}"); }
await Wait.Until(() => Application.isPlaying && SaveSystem.I && Time.frameCount > 5);
await Frames(5);
var sv = SaveSystem.I;
Check("loaded from backup", sv.HasLoaded && RoomTheme.I.WallIndex == 2, $"loaded={sv.HasLoaded} wall={RoomTheme.I.WallIndex}");
var old = sv;
sv.DeleteAndRestart();
await Wait.Until(() => SaveSystem.I && SaveSystem.I != old);
await Frames(10);
sv = SaveSystem.I;
Check("reset: no save", !sv.HasLoaded && !File.Exists(sv.FilePath + ".bak"), $"loaded={sv.HasLoaded}");
Check("reset: defaults", RoomTheme.I.WallIndex == 0 && GiftBag.I.Total == 1 && Wallet.I.Sand == Wallet.I.balance.startingSand, $"wall={RoomTheme.I.WallIndex} gifts={GiftBag.I.Total} sand={Wallet.I.Sand}");
Check("reset: new game empty room + prologue", FurnitureManager.I.Placed.Count == 0 && Inventory.I.Items.Sum(e => e.count) == 0 && PrologueController.Active, $"placed={FurnitureManager.I.Placed.Count} inv={Inventory.I.Items.Sum(e => e.count)} prologue={PrologueController.Active}");
PrologueController.I.Skip();
return $"pass={pass} fail={fail}\n" + string.Join("\n", log);
