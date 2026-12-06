// 저장 1단계: 상태를 바꾸고 저장한다
using System.Linq; using System.Threading.Tasks; using System.Collections.Generic; using UnityEngine; using SandFriends;
async Task Frames(int n) { int t = Time.frameCount + n; await Wait.Until(() => Time.frameCount >= t); }
await Wait.Until(() => Application.isPlaying && SaveSystem.I && Time.frameCount > 10);
await Frames(30);
var log = new List<string>();
var sv = SaveSystem.I;
log.Add($"disabled={SaveSystem.Disabled} loaded={sv.HasLoaded} path={sv.FilePath}");
CharacterController2D Ch(string id) => CharacterController2D.All.First(c => c.config.id == id);
var cat = sv.furnitureCatalog;
var placedIds = FurnitureManager.I.Placed.Select(f => f.data.id).ToList();
var buy = cat.First(d => !placedIds.Contains(d.id) && Inventory.I.Count(d) == 0);
Inventory.I.Add(buy, 2);
// 꾸미기: 보관함에서 하나 꺼내 놓고, 기존 가구 하나 뒤집기
var dm = DecorateMode.I;
dm.Enter();
// 새 게임은 빈방: 뒤집어 볼 가구를 하나 먼저 놓는다
if (!FurnitureManager.I.Placed.Any()) { var b0 = cat.First(d => d != buy && d.starPrice == 0); Inventory.I.Add(b0, 1); dm.PlaceFromInventory(b0); dm.Select(null); }
bool placed = dm.PlaceFromInventory(buy);
dm.Select(null);
var f0 = FurnitureManager.I.Placed.First(f => f.data != buy);
f0.PickUp(); f0.SetFlipped(!f0.Flipped); f0.PutDown(f0.transform.position);
dm.Complete();
RoomTheme.I.SetWall(2); RoomTheme.I.SetFloor(3);
var star = sv.giftCatalog.First(g => g.id == "star_candy");
GiftBag.I.Add(star, 2);
var umong = Ch("Umong"); var mongzi = Ch("Mongzi");
AffectionSystem.I.Add(umong, 30, "test");
if (!umong.State.knownGiftTastes.Contains("storybook")) umong.State.knownGiftTastes.Add("storybook");
umong.State.discovered.Add("TEST_DISC");
umong.State.furnitureUses["TEST_F"] = 3;
umong.State.cooldowns["TEST_CD"] = GameClock.I.GameSeconds + 1e9;
mongzi.State.needs = new[] { 11f, 22f, 33f, 44f };
DustManager.I.ClearAll();
await Frames(5);
Wallet.I.SetSand(777);
int added = DustManager.I.SimulateAway(4f);
bool ok = sv.Save();
log.Add($"placedFromInv={placed} buy={buy.id} dustAdded={added} save={ok} placedCount={FurnitureManager.I.Placed.Count} flipped={f0.data.id}:{f0.Flipped}");
return string.Join("\n", log);
