// 앞뒤 정렬: 화면 아래에 놓일수록 앞. 의자 뒤에 선 친구는 가려지고, 앞에 선 친구·가구는 가린다. 앉은 친구만 그 가구 바로 앞(식탁은 뒤)
using System; using System.Collections.Generic; using System.Linq; using System.Reflection; using System.Threading.Tasks;
using UnityEngine; using SandFriends; using SandFriends.UI;
var log = new List<string>(); int pass = 0, fail = 0;
void Check(string name, bool ok, string detail = "") { if (ok) pass++; else fail++; log.Add($"{(ok ? "PASS" : "FAIL")} {name} {detail}"); }
async Task Frames(int n) { int t = Time.frameCount + n; await Wait.Until(() => Time.frameCount >= t); }
await Wait.Until(() => Application.isPlaying && FurnitureManager.I && RoomGrid.I && Time.frameCount > 20);
await Frames(5);
var ui = UnityEngine.Object.FindAnyObjectByType<HomeUIController>();
if (ui.OfflineOpen) ui.ClaimOffline();
ui.CloseConfirm(); ui.CloseDaily(); ui.CloseSettings();
if (FriendInteractions.I) { FriendInteractions.I.autoStart = false; FriendInteractions.I.greetEnabled = false; }
var fm = FurnitureManager.I; var grid = RoomGrid.I; var wr = grid.WorldRect;
CharacterController2D Ch(string id) => CharacterController2D.All.First(c => c.config.id == id);
var umong = Ch("Umong"); var mongzi = Ch("Mongzi"); var dam = Ch("Dam");
var planProp = typeof(CharacterController2D).GetProperty("CurrentPlan");
var phaseProp = typeof(CharacterController2D).GetProperty("CurrentPhase");
var timer = typeof(CharacterController2D).GetField("_timer", BindingFlags.Instance | BindingFlags.NonPublic);
T Load<T>(Func<T, bool> pick) where T : UnityEngine.Object => UnityEditor.AssetDatabase.FindAssets("t:" + typeof(T).Name).Select(g => UnityEditor.AssetDatabase.LoadAssetAtPath<T>(UnityEditor.AssetDatabase.GUIDToAssetPath(g))).First(pick);
void Still(CharacterController2D c) { if (c.IsHeld) c.EndHold(); c.BeginScripted(); c.EndScripted(100000f); }
void At(CharacterController2D c, Vector2 p) => c.transform.position = new Vector3(p.x, p.y, c.transform.position.z);
int O(SpriteRenderer r) => r.sortingOrder;
var spawned = new List<Furniture>();
Furniture Put(string id, Vector2 p) { var f = fm.Spawn(Load<FurnitureData>(d => d.id == id), p); spawned.Add(f); return f; }
try
{
    foreach (var c in new[] { umong, mongzi, dam }) Still(c);
    var basePt = new Vector2(wr.xMin + wr.width * 0.5f, wr.yMin + wr.height * 0.45f);
    var chair = Put("rocking_chair", basePt);
    var top = chair.Renderer.bounds.max.y;
    Check("chair is tall enough to overlap", top - chair.transform.position.y > 0.6f, $"{top - chair.transform.position.y:0.00}");

    // 의자 뒤(발이 의자 아랫변보다 위, 그림 안쪽)에 선 친구는 의자에 가려진다
    At(mongzi, new Vector2(basePt.x, basePt.y + 0.35f)); await Frames(2);
    Check("friend behind chair is drawn behind it", O(mongzi.motion.spriteRenderer) < O(chair.Renderer), $"{O(mongzi.motion.spriteRenderer)} vs {O(chair.Renderer)}");
    At(mongzi, new Vector2(basePt.x, basePt.y - 0.3f)); await Frames(2);
    Check("friend in front of chair is drawn in front", O(mongzi.motion.spriteRenderer) > O(chair.Renderer));

    // 의자에 앉은 친구는 발이 의자 아랫변보다 위여도 의자 앞에
    int slot = Mathf.Max(0, chair.Reserve(umong, chair.transform.position));
    var bd = Load<BehaviorData>(b => b.id == "U006");
    planProp.SetValue(umong, new ActionPlan { kind = PlanKind.Behavior, behavior = bd, furniture = chair, slot = slot });
    phaseProp.SetValue(umong, CharacterController2D.Phase.Interacting);
    At(umong, chair.GetUsePoint(slot)); timer.SetValue(umong, 100000f);
    await Frames(2);
    Check("seated friend drawn over the chair", O(umong.motion.spriteRenderer) > O(chair.Renderer), $"{O(umong.motion.spriteRenderer)} vs {O(chair.Renderer)} y={umong.transform.position.y - basePt.y:0.00}");
    At(mongzi, new Vector2(basePt.x + 0.2f, basePt.y + 0.35f)); await Frames(2);
    Check("friend standing behind is behind the seated friend too", O(mongzi.motion.spriteRenderer) < O(umong.motion.spriteRenderer));

    // 가구끼리: 아래에 놓인 화분이 앞
    var plant = Put("plant", new Vector2(basePt.x + 0.6f, basePt.y - 0.4f)); await Frames(2);
    Check("lower plant in front of chair", O(plant.Renderer) > O(chair.Renderer));
    plant.transform.position = new Vector3(basePt.x + 0.6f, basePt.y + 0.4f, 0); await Frames(2);
    Check("higher plant behind chair", O(plant.Renderer) < O(chair.Renderer));
    // 친구와 화분: 아래가 앞
    At(dam, new Vector2(basePt.x + 0.6f, basePt.y + 0.1f)); await Frames(2);
    Check("friend lower than plant is in front", O(dam.motion.spriteRenderer) > O(plant.Renderer));
    At(dam, new Vector2(basePt.x + 0.6f, basePt.y + 0.7f)); await Frames(2);
    Check("friend higher than plant is behind", O(dam.motion.spriteRenderer) < O(plant.Renderer));

    // 소파 둘: 아래쪽 소파가 앞, 위쪽 소파에 앉은 친구는 아래쪽 소파에 가려진다
    var sofaBack = Put("sofa", new Vector2(basePt.x - 1.8f, basePt.y + 0.5f));
    var sofaFront = Put("sofa", new Vector2(basePt.x - 1.8f, basePt.y - 0.1f));
    await Frames(2);
    Check("lower sofa in front", O(sofaFront.Renderer) > O(sofaBack.Renderer));
    Still(umong); chair.Release(umong);
    int s2 = Mathf.Max(0, sofaBack.Reserve(umong, sofaBack.transform.position));
    planProp.SetValue(umong, new ActionPlan { kind = PlanKind.Behavior, behavior = bd, furniture = sofaBack, slot = s2 });
    phaseProp.SetValue(umong, CharacterController2D.Phase.Interacting);
    At(umong, sofaBack.GetUsePoint(s2)); timer.SetValue(umong, 100000f);
    await Frames(2);
    Check("seated on back sofa: over its sofa, under the front sofa", O(umong.motion.spriteRenderer) > O(sofaBack.Renderer) && O(umong.motion.spriteRenderer) < O(sofaFront.Renderer),
        $"{O(sofaBack.Renderer)} < {O(umong.motion.spriteRenderer)} < {O(sofaFront.Renderer)}");

    // 식탁처럼 뒤에 앉는 가구는 그 가구 뒤
    var table = Put("tea_table", new Vector2(basePt.x + 1.8f, basePt.y + 0.2f)); await Frames(1);
    Still(umong); sofaBack.Release(umong);
    int s3 = Mathf.Max(0, table.Reserve(umong, table.transform.position));
    planProp.SetValue(umong, new ActionPlan { kind = PlanKind.Behavior, behavior = Load<BehaviorData>(b => b.id == "U007"), furniture = table, slot = s3 });
    phaseProp.SetValue(umong, CharacterController2D.Phase.Interacting);
    At(umong, table.GetUsePoint(s3)); timer.SetValue(umong, 100000f);
    await Frames(2);
    bool front = table.data.userInFront;
    Check("table user on the right side of the table", front ? O(umong.motion.spriteRenderer) > O(table.Renderer) : O(umong.motion.spriteRenderer) < O(table.Renderer), $"inFront={front}");

    // 바닥에 까는 가구는 언제나 아래, 들린 친구는 언제나 위
    var rug = Put("rug_oval", new Vector2(basePt.x, basePt.y - 1.2f)); await Frames(2);
    Check("rug under everyone", O(rug.Renderer) < O(chair.Renderer) && O(rug.Renderer) < O(mongzi.motion.spriteRenderer));
    mongzi.BeginHold(mongzi.transform.position + Vector3.up); await Frames(2);
    Check("held friend on top", O(mongzi.motion.spriteRenderer) >= 30000);
    mongzi.EndHold();
}
finally
{
    foreach (var c in new[] { umong, mongzi, dam }) { if (c.IsHeld) c.EndHold(); c.BeginScripted(); c.EndScripted(1f); }
    foreach (var f in spawned) if (f) fm.Remove(f);
    if (FriendInteractions.I) { FriendInteractions.I.autoStart = true; FriendInteractions.I.greetEnabled = true; }
}
log.Add($"pass={pass} fail={fail}");
return string.Join("\n", log);
