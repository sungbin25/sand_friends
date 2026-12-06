// Phase 2 확인: 가상 마우스로 꾸미기 드래그·UI 판별, 보관/취소/완료, 배치 보장, 길찾기, 사용 중 가구 치우기, 선호 공개
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;
using SandFriends;
using SandFriends.UI;

var log = new List<string>();
int pass = 0, fail = 0;
void Check(string name, bool ok, string detail = "") { if (ok) pass++; else fail++; log.Add($"{(ok ? "PASS" : "FAIL")} {name} {detail}"); }
async Task Frames(int n) { int target = Time.frameCount + n; await Wait.Until(() => Time.frameCount >= target); }
async Task Secs(float s) { float end = Time.realtimeSinceStartup + s; while (Time.realtimeSinceStartup < end) await Frames(1); }

await Wait.Until(() => Application.isPlaying && UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "Home" && Time.frameCount > 10);
await Secs(1f);
// 친구끼리 장면은 시간대(밤 창밖 구경·잘 자 인사 등)에 따라 저절로 일어나 배치 보장을 가로챈다: 이 묶음에서는 끈다 (장면은 InteractionCheck에서)
var fiP = SandFriends.FriendInteractions.I; bool fiAuto0 = fiP && fiP.autoStart; if (fiP) { fiP.autoStart = false; fiP.Cancel(); }

var oldBehavior = InputSystem.settings.editorInputBehaviorInPlayMode;
InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
var oldBg = InputSystem.settings.backgroundBehavior; InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;   // 에디터가 OS 포커스를 잃어도 가상 입력 처리
UnityEditor.EditorWindow.FocusWindowIfItsOpen(typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.GameView"));   // 가상 입력이 게임으로 가도록
var mouse = InputSystem.AddDevice<Mouse>("Phase2TestMouse");
void Send(Vector2 p, bool down) { mouse.MakeCurrent(); InputSystem.QueueStateEvent(mouse, new MouseState { position = p }.WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Left, down)); }
async Task Press(Vector2 p) { Send(p, false); await Frames(2); Send(p, true); await Frames(2); }
async Task Release(Vector2 p) { Send(p, false); await Frames(3); }
async Task Drag(Vector2 a, Vector2 b) { await Press(a); for (int i = 1; i <= 12; i++) { Send(Vector2.Lerp(a, b, i / 12f), true); await Frames(1); } await Frames(2); }

var ui = Object.FindAnyObjectByType<HomeUIController>();
var dm = DecorateMode.I; var grid = RoomGrid.I; var inv = Inventory.I; var fm = FurnitureManager.I;
Camera cam = Camera.main;
Vector2 W2S(Vector2 w) => cam.WorldToScreenPoint(new Vector3(w.x, w.y, 0));
Furniture Find(string id) => fm.Placed.FirstOrDefault(f => f && f.data.id == id && f.gameObject.activeInHierarchy);
var msgs = new List<string>(); dm.Message += m => msgs.Add(m);

try
{
    // ---------- 1. 꾸미기 드래그 ----------
    ui.OpenDecorate();
    await Secs(1.0f);   // 카메라가 시트 위로 내려올 때까지
    Check("decorate enters", dm.Active && ui.Root.Q("nav").ClassListContains("hidden"));
    float camY = cam.transform.position.y;
    Check("camera lowers in decorate", camY < -0.2f, $"camY={camY:F2}");
    // 바닥 아래 끝(-4.5)이 시트 위에 보이는지
    float sheetFrac = ui.DecorateSheetFraction();
    float floorScreen = W2S(new Vector2(0, -4.5f)).y / Screen.height;
    Check("whole floor above decorate sheet", floorScreen > sheetFrac, $"floorBottom@{floorScreen:F2} sheetTop@{sheetFrac:F2}");

    var cushion = Find("cushion");
    Vector2 start = cushion.transform.position;
    Vector2 grabW = cushion.Renderer.bounds.center;
    Vector2 target = grid.origin + new Vector2(8 * 0.5f + 0.5f, 3 * 0.5f);   // 칸 (8,3), 2x1
    await Drag(W2S(grabW), W2S(grabW + (target - start)));
    Check("drag shows valid", dm.SelectedProblem == null && dm.Selected == cushion, dm.SelectedProblem ?? "");
    await Release(W2S(grabW + (target - start)));
    Vector2 now = cushion.transform.position;
    Check("drop snaps to target", (now - target).magnitude < 0.01f, $"pos={now} target={target}");
    Check("grid occupied at new cells", grid.OccupantAt(new Vector2Int(8, 3)) == cushion && grid.OccupantAt(new Vector2Int(9, 3)) == cushion);
    Check("old cells freed", grid.OccupantAt(new Vector2Int(3, 4)) == null && grid.OccupantAt(new Vector2Int(4, 4)) == null);

    // 놓을 수 없는 자리 (책장 위)
    var shelf = Find("bookshelf");
    Vector2 bad = shelf.transform.position;
    grabW = cushion.Renderer.bounds.center; start = cushion.transform.position;
    msgs.Clear();
    await Drag(W2S(grabW), W2S(grabW + (bad - start)));
    string problem = dm.SelectedProblem;
    Check("drag over shelf shows invalid", problem != null, problem ?? "null");
    Check("invalid tint red", cushion.Renderer.color.g < 0.8f);
    await Release(W2S(grabW + (bad - start)));
    Check("invalid drop returns to start", ((Vector2)cushion.transform.position - start).magnitude < 0.01f, $"pos={(Vector2)cushion.transform.position}");
    Check("invalid drop message", msgs.Count > 0, msgs.LastOrDefault() ?? "");

    // UI 위 누르기: 선택이 바뀌지 않아야 한다 (시트의 빈 곳)
    var sel = dm.Selected;
    // 시트의 버튼이 아닌 곳 ("보관함" 제목). 보관함 카드·보관 버튼을 누르면 선택이 바뀌는 게 맞다
    var tabsRow = ui.Root.Q("deco-tabs").worldBound;   // 탭 줄 오른쪽 빈 곳
    float pk = Screen.height / ui.Root.layout.height;
    Vector2 uiPoint = new Vector2((tabsRow.xMax - 40f) * pk, Screen.height - tabsRow.center.y * pk);
    Check("IsPointerOverUI on sheet", ui.IsPointerOverUI(uiPoint));
    await Press(uiPoint); await Release(uiPoint);
    Check("press on UI keeps selection", dm.Selected == sel);
    // 빈 바닥 누르기: 선택 해제
    Vector2 empty = W2S(grid.origin + new Vector2(6.25f, 4.25f));
    Check("IsPointerOverUI false on room", !ui.IsPointerOverUI(empty));
    await Press(empty); await Release(empty);
    Check("press on empty floor clears selection", dm.Selected == null, dm.Selected ? dm.Selected.name : "");

    // ---------- 2. 보관함 / 보관 / 취소 ----------
    var plate = ui.catalog.First(d => d.id == "snack_plate");
    var ball = ui.catalog.First(d => d.id == "ball");
    int placed0 = dm.PlacedCount;
    Check("place from inventory", dm.PlaceFromInventory(plate) && dm.PlacedCount == placed0 + 1 && inv.Count(plate) == 0);
    var spawned = dm.Selected;
    Check("spawned is valid spot", spawned && grid.CanPlace(plate, spawned.transform.position, spawned, out _));
    dm.StoreSelected();
    Check("store spawned returns to inventory", inv.Count(plate) == 1 && dm.PlacedCount == placed0);
    dm.Select(cushion); dm.StoreSelected();
    Check("store existing hides it", !cushion.gameObject.activeSelf && inv.Count(cushion.data) == 1);
    ui.CancelDecorate();
    await Frames(2);
    Check("cancel restores stored furniture", cushion && cushion.gameObject.activeSelf && cushion.IsPlacedOnGrid);
    Check("cancel restores original position", ((Vector2)cushion.transform.position - (grid.origin + new Vector2(3 * 0.5f + 0.5f, 4 * 0.5f))).magnitude < 0.01f, $"pos={(Vector2)cushion.transform.position}");
    Check("cancel restores inventory", inv.Count(plate) == 1 && inv.Count(ball) == 1 && inv.Count(cushion.data) == 0);
    Check("cancel restores grid", grid.OccupantAt(new Vector2Int(3, 4)) == cushion && grid.OccupantAt(new Vector2Int(8, 3)) == null);
    await Secs(0.8f);
    Check("camera returns", Mathf.Abs(cam.transform.position.y - (-6.4f + cam.orthographicSize)) < 0.05f, $"camY={cam.transform.position.y:F2}");

    // ---------- 3. 완료 + 배치 보장 ----------
    var notified = new List<Furniture>();
    fm.FurniturePlaced += f => notified.Add(f);
    ui.OpenDecorate();
    dm.PlaceFromInventory(plate); var plateF = dm.Selected;
    dm.PlaceFromInventory(ball); var ballF = dm.Selected;
    ui.CompleteDecorate();
    Check("complete notifies new furniture", notified.Contains(plateF) && notified.Contains(ballF), $"n={notified.Count}");

    // 길찾기·충돌 관찰 + 보장 확인 (최대 45초)
    var used = new HashSet<Furniture>();
    int intrusions = 0; string intrusionInfo = "";
    float clockScale = Object.FindAnyObjectByType<GameClock>().TimeScale;
    float until = Time.realtimeSinceStartup + Mathf.Max(8f, 45f / clockScale);
    while (Time.realtimeSinceStartup < until && !(used.Contains(plateF) && used.Contains(ballF)))
    {
        foreach (var c in CharacterController2D.All)
        {
            if (c.CurrentPlan.furniture && c.CurrentPhase == CharacterController2D.Phase.Interacting) used.Add(c.CurrentPlan.furniture);
            var occ = grid.OccupantAt(grid.WorldToCell(c.transform.position));
            if (occ && c.CurrentPhase == CharacterController2D.Phase.Moving && occ != c.CurrentPlan.furniture)
            { intrusions++; intrusionInfo = $"{c.name} in {occ.name}"; }
        }
        await Frames(1);
    }
    Check("guarantee: plate used", used.Contains(plateF));
    Check("guarantee: ball used", used.Contains(ballF));
    Check("walkers avoid furniture cells", intrusions == 0, $"frames={intrusions} {intrusionInfo}");

    // A* 경로 직접 확인: 책장 너머로 가는 경로가 막힌 칸을 지나지 않는지
    var path = grid.FindPath(grid.origin + new Vector2(0.25f, 3.75f), grid.origin + new Vector2(6.25f, 3.75f), null);
    bool clear = path != null && path.Count > 0;
    if (clear) for (int i = 1; i < path.Count; i++) if (!grid.LineClear(path[i - 1], path[i], null)) clear = false;
    Check("A* path is clear", clear, $"points={path?.Count}");

    // ---------- 4. 사용 중인 가구 치우기 ----------
    CharacterController2D user = null; Furniture inUse = null;
    until = Time.realtimeSinceStartup + 40f;
    while (Time.realtimeSinceStartup < until && user == null)
    {
        foreach (var c in CharacterController2D.All)
            if (c.CurrentPhase == CharacterController2D.Phase.Interacting && c.CurrentPlan.furniture) { user = c; inUse = c.CurrentPlan.furniture; break; }
        await Frames(2);
    }
    Check("found a friend using furniture", user != null, user ? $"{user.name} on {inUse.name}" : "");
    if (user)
    {
        ui.OpenDecorate();
        dm.Select(inUse); dm.StoreSelected();
        await Frames(2);
        Check("user released on store", user.CurrentPlan.furniture != inUse && inUse.ReservedCount() == 0, $"phase={user.CurrentPhase} plan={user.CurrentPlan.kind}");
        ui.CancelDecorate();
        await Frames(2);
        Vector2 p0 = user.transform.position; var ph0 = user.CurrentPhase;
        await Secs(Mathf.Max(3f, 12f / clockScale));
        Check("friend keeps living after removal", ((Vector2)user.transform.position - p0).magnitude > 0.05f || user.CurrentPhase != ph0 || user.CurrentPhase == CharacterController2D.Phase.Interacting, $"phase={user.CurrentPhase}");
        // 드래그로 들어 올리는 경우
        CharacterController2D u2 = null; Furniture f2 = null;
        until = Time.realtimeSinceStartup + 40f;
        while (Time.realtimeSinceStartup < until && u2 == null)
        {
            foreach (var c in CharacterController2D.All)
                if (c.CurrentPhase == CharacterController2D.Phase.Interacting && c.CurrentPlan.furniture) { u2 = c; f2 = c.CurrentPlan.furniture; break; }
            await Frames(2);
        }
        if (u2)
        {
            ui.OpenDecorate(); await Secs(1f);
            Vector2 g2 = f2.Renderer.bounds.center;
            await Drag(W2S(g2), W2S(g2 + new Vector2(0.6f, 0f)));
            Check("drag pickup releases user", u2.CurrentPlan.furniture != f2 && f2.ReservedCount() == 0, $"{u2.name} on {f2.name} phase={u2.CurrentPhase} selected={dm.Selected?.name} held={!f2.Interactable} reserved={f2.ReservedCount()}");
            await Release(W2S(g2 + new Vector2(0.6f, 0f)));
            ui.CancelDecorate();
        }
        else Check("drag pickup releases user", false, "no user found in time");
    }

    // ---------- 5. 선호 공개 / 친구 화면 ----------
    var revealed = CharacterController2D.All.Where(c => { var fav = ui.FavoriteFurniture(c.config); return fav && c.State.HasUsed(fav.id); }).Select(c => c.name).ToList();
    ui.OpenFriends(); await Secs(0.6f);
    var vals = ui.Root.Query<Label>(className: "friend-val").ToList().Select(l => l.text).ToList();
    int known = vals.Count(v => v != "???" && !v.Contains("/"));
    Check("friends screen lists 3 friends", ui.Root.Query(className: "friend-card").ToList().Count == 3);
    Check("revealed favorites shown", known >= revealed.Count, $"revealedFav=[{string.Join(",", revealed)}] shownValues={known} periodsRevealed={CharacterController2D.All.Count(c => c.State.preferredPeriodRevealed)}");
    ui.CloseFriends();
}
catch (System.Exception e) { fail++; log.Add("EXCEPTION " + e); }
finally
{
    InputSystem.RemoveDevice(mouse);
    InputSystem.settings.editorInputBehaviorInPlayMode = oldBehavior;
    InputSystem.settings.backgroundBehavior = oldBg;
    if (fiP) fiP.autoStart = fiAuto0;
}
return $"pass={pass} fail={fail}\n" + string.Join("\n", log);
