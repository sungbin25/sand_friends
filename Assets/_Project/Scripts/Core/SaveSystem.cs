using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SandFriends
{
    /// <summary>
    /// 진행 상황 저장·불러오기 (기기 안 JSON 파일 하나 + 직전 파일 백업).
    /// 다른 시스템이 Awake에서 기본값을 채운 뒤, 친구들이 Start에서 움직이기 전에 불러와 덮어쓴다.
    /// 무언가 바뀌면 잠시 뒤 저장하고, 그 밖에도 주기적으로, 앱이 내려가거나 꺼질 때 저장한다.
    /// 꾸미는 중에는 방(가구·보관함·벽지)을 마지막으로 확정된 상태로 남긴다.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class SaveSystem : MonoBehaviour
    {
        public static SaveSystem I { get; private set; }

        [Tooltip("저장 id → 에셋을 찾는 목록")]
        public FurnitureData[] furnitureCatalog;
        public GiftData[] giftCatalog;
        public string fileName = "save.json";
        [Tooltip("변화가 없어도 이 간격마다 저장 (욕구·호감도처럼 조금씩 바뀌는 값)")]
        public float autosaveSeconds = 20f;
        [Tooltip("무언가 바뀐 뒤 저장까지 기다리는 시간 (연속 변화를 한 번에 저장)")]
        public float changeDelaySeconds = 1f;
        [Tooltip("비운 시간을 게임 시계에 더할 때의 상한 (시간)")]
        public float maxAwayHours = 24f * 30f;

        /// <summary>불러온 저장이 있으면 true (첫 실행이면 false).</summary>
        public bool HasLoaded { get; private set; }
        /// <summary>지난 저장 뒤로 자리를 비운 시간 (시간).</summary>
        public float AwayHours { get; private set; }
        public DateTime LastSaveUtc { get; private set; }
        public event Action Saved;

        public string FilePath => Path.Combine(Application.persistentDataPath, fileName);
        string BackupPath => FilePath + ".bak";
        string TempPath => FilePath + ".tmp";

        SaveData _lastSaved;      // 꾸미는 중에는 방 정보를 여기서 가져온다
        bool _dirty, _blocked;
        float _dirtySince, _nextAutosave;

        // ---------- 끄기 (에디터 테스트용) ----------
        public const string EditorDisableKey = "SandFriends.SaveDisabled";

        /// <summary>에디터에서 자동 테스트가 돌 때는 불러오지도 저장하지도 않는다.</summary>
        public static bool Disabled
        {
            get
            {
#if UNITY_EDITOR
                return UnityEditor.EditorPrefs.GetBool(EditorDisableKey, false);
#else
                return false;
#endif
            }
        }

        void Awake() => I = this;

        void OnDestroy()
        {
            if (I == this) I = null;
            Subscribe(false);
        }

        void Start()
        {
            if (!Disabled) Load();
            if (DustManager.I) DustManager.I.Init(HasLoaded ? _loadedDust : 0, AwayHours, HasLoaded ? _loadedSparkle : 0.0);
            if (OfflineReward.I) OfflineReward.I.Begin(HasLoaded, AwayHours, HasLoaded ? _loadedDust : 0, HasLoaded ? _loadedPending : 0);
            if (AlbumSystem.I) AlbumSystem.I.Begin(HasLoaded ? _loadedAlbum : null);
            if (DailySystem.I) DailySystem.I.Begin(HasLoaded ? _loadedDaily : null);
            Subscribe(true);
            _nextAutosave = Time.unscaledTime + autosaveSeconds;
            _ready = true;
        }

        /// <summary>불러오기(Start)를 마쳤는지. 그 전에 저장하면 빈 새 게임 상태로 저장 파일을 덮어쓴다
        /// (앱이 포커스 없이 켜지면 Start보다 먼저 OnApplicationFocus(false)·OnApplicationPause가 온다).</summary>
        bool _ready;

        /// <summary>첫날 프롤로그를 보거나 건너뛰었는지 (저장 없음 = 새 게임 = false).</summary>
        public bool PrologueDone { get; set; }

        int _loadedDust, _loadedPending;
        AlbumSave _loadedAlbum;
        DailySave _loadedDaily;
        double _loadedSparkle;

        void Update()
        {
            if (Disabled || _blocked) return;
            float now = Time.unscaledTime;
            if ((_dirty && now - _dirtySince >= changeDelaySeconds) || now >= _nextAutosave) Save();
        }

        void OnApplicationPause(bool paused) { if (paused) Save(); }
        void OnApplicationFocus(bool focus) { if (!focus) Save(); }
        void OnApplicationQuit() => Save();

        // ---------- 변화 감지 ----------

        void Subscribe(bool on)
        {
            if (on)
            {
                if (Wallet.I) Wallet.I.Changed += OnWallet;
                if (Inventory.I) Inventory.I.Changed += MarkDirty;
                if (GiftBag.I) GiftBag.I.Changed += MarkDirty;
                if (RoomTheme.I) RoomTheme.I.Changed += MarkDirty;
                if (DecorateMode.I) DecorateMode.I.StateChanged += OnDecorate;
                AffectionSystem.Gained += OnAffection;
                DustManager.CountChanged += OnDust;
                GiftSystem.Received += OnGift;
                FriendBonds.Changed += OnBond;
                if (AlbumSystem.I) AlbumSystem.I.Changed += MarkDirty;
                if (DailySystem.I) DailySystem.I.Changed += MarkDirty;
                if (Wallet.I) Wallet.I.StarsChanged += OnStars;
            }
            else
            {
                if (Wallet.I) Wallet.I.Changed -= OnWallet;
                if (Inventory.I) Inventory.I.Changed -= MarkDirty;
                if (GiftBag.I) GiftBag.I.Changed -= MarkDirty;
                if (RoomTheme.I) RoomTheme.I.Changed -= MarkDirty;
                if (DecorateMode.I) DecorateMode.I.StateChanged -= OnDecorate;
                AffectionSystem.Gained -= OnAffection;
                DustManager.CountChanged -= OnDust;
                GiftSystem.Received -= OnGift;
                FriendBonds.Changed -= OnBond;
                if (AlbumSystem.I) AlbumSystem.I.Changed -= MarkDirty;
                if (DailySystem.I) DailySystem.I.Changed -= MarkDirty;
                if (Wallet.I) Wallet.I.StarsChanged -= OnStars;
            }
        }

        // 모래알은 몇 초마다 조금씩 들어오므로 쓸 때만 바로 저장하고, 버는 것은 주기 저장에 맡긴다
        void OnWallet(int delta, string reason) { if (delta < 0) MarkDirty(); }
        void OnBond(string a, string b, int value) => MarkDirty();
        void OnAffection(CharacterController2D c, int amount, string reason) => MarkDirty();
        void OnStars(int delta, string reason) { if (reason != "load") MarkDirty(); }
        void OnDust(int count) => MarkDirty();
        void OnGift(CharacterController2D c, GiftData g, GiftResult r) => MarkDirty();
        bool _wasDecorating;
        void OnDecorate()
        {
            bool now = DecorateMode.I && DecorateMode.I.Active;
            if (_wasDecorating && !now) MarkDirty();   // 완료·취소로 방이 확정됨
            _wasDecorating = now;
        }

        public void MarkDirty()
        {
            if (!_dirty) _dirtySince = Time.unscaledTime;
            _dirty = true;
        }

        // ---------- 저장 ----------

        /// <summary>지금 상태를 저장 데이터로 만든다 (파일에 쓰지 않음).</summary>
        public SaveData Capture()
        {
            var d = new SaveData
            {
                savedUtcTicks = DateTime.UtcNow.Ticks,
                gameSeconds = GameClock.I ? GameClock.I.GameSeconds : 0.0,
                sand = Wallet.I ? Wallet.I.Sand : 0,
                stars = Wallet.I ? Wallet.I.Stars : 0,
                daily = DailySystem.I ? DailySystem.I.Capture() : new DailySave(),
                dust = DustManager.I ? DustManager.I.Count : 0,
                sparkleUntil = DustManager.I ? DustManager.I.SparkleUntil : 0.0,
                pendingOffline = OfflineReward.I ? OfflineReward.I.PendingAmount : 0,
                album = AlbumSystem.I ? AlbumSystem.I.Capture() : new AlbumSave(),
                prologueDone = PrologueDone,
                bonds = FriendBonds.I ? FriendBonds.I.Capture() : new List<BondSave>(),
            };

            bool decorating = DecorateMode.I && DecorateMode.I.Active;
            if (decorating && _lastSaved != null)
            {
                // 꾸미던 중이면 들어가기 전(=마지막으로 확정된) 방을 남긴다
                d.inventory = _lastSaved.inventory;
                d.furniture = _lastSaved.furniture;
                d.wall = _lastSaved.wall;
                d.floor = _lastSaved.floor;
                d.window = _lastSaved.window;
            }
            else
            {
                if (Inventory.I)
                    foreach (var e in Inventory.I.Items)
                        if (e.data && e.count > 0) d.inventory.Add(new IdCount { id = e.data.id, count = e.count });
                if (FurnitureManager.I)
                    foreach (var f in FurnitureManager.I.Placed)
                        if (f && f.data && f.gameObject.activeInHierarchy)
                            d.furniture.Add(new PlacedFurniture
                            {
                                id = f.data.id, instanceId = f.instanceId,
                                x = f.transform.position.x, y = f.transform.position.y, flipped = f.Flipped,
                            });
                var theme = RoomTheme.I;
                if (theme)
                {
                    d.wall = OptionId(theme.walls, theme.WallIndex);
                    d.floor = OptionId(theme.floors, theme.FloorIndex);
                    d.window = OptionId(theme.windows, theme.WindowIndex);
                }
            }

            if (GiftBag.I)
                foreach (var e in GiftBag.I.Items)
                    if (e.gift && e.count > 0) d.gifts.Add(new IdCount { id = e.gift.id, count = e.count });

            foreach (var c in CharacterController2D.All)
            {
                if (!c || !c.config) continue;
                var s = c.State;
                var cs = new CharacterSave { id = c.config.id, state = s };
                // 들려 있거나 떨어지는 중이면 자리는 남기지 않는다 (불러올 때 원래 자리 근처 빈 곳)
                if (!c.IsHeld && !c.IsDropping)
                {
                    cs.hasPosition = true;
                    cs.x = c.transform.position.x; cs.y = c.transform.position.y;
                }
                cs.discovered.AddRange(s.discovered);
                foreach (var kv in s.cooldowns) { cs.cooldownIds.Add(kv.Key); cs.cooldownUntil.Add(kv.Value); }
                foreach (var kv in s.furnitureUses) { cs.furnitureUseIds.Add(kv.Key); cs.furnitureUseCounts.Add(kv.Value); }
                d.characters.Add(cs);
            }
            return d;
        }

        /// <summary>파일에 쓴다. 꺼져 있으면 아무것도 하지 않는다.</summary>
        public bool Save()
        {
            if (Disabled || _blocked || !_ready) return false;
            if (PrologueController.Active) return false;   // 프롤로그 중에는 남기지 않는다 (도중에 끄면 다음에 처음부터)
            var data = Capture();
            try
            {
                string json = JsonUtility.ToJson(data);
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                File.WriteAllText(TempPath, json);
                // 쓰다가 꺼져도 하나는 남도록: 기존 파일 → .bak, 임시 파일 → 본 파일
                if (File.Exists(FilePath)) File.Copy(FilePath, BackupPath, true);
                if (File.Exists(FilePath)) File.Delete(FilePath);
                File.Move(TempPath, FilePath);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[SaveSystem] 저장 실패: {e.Message}");
                return false;
            }
            _lastSaved = data;
            _dirty = false;
            _nextAutosave = Time.unscaledTime + autosaveSeconds;
            LastSaveUtc = new DateTime(data.savedUtcTicks, DateTimeKind.Utc);
            Saved?.Invoke();
            return true;
        }

        // ---------- 불러오기 ----------

        SaveData ReadFile()
        {
            foreach (var path in new[] { FilePath, BackupPath })
            {
                try
                {
                    if (!File.Exists(path)) continue;
                    var d = JsonUtility.FromJson<SaveData>(File.ReadAllText(path));
                    if (d != null && d.savedUtcTicks > 0) return d;
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[SaveSystem] {Path.GetFileName(path)} 읽기 실패: {e.Message}");
                }
            }
            return null;
        }

        void Load()
        {
            var d = ReadFile();
            if (d == null) return;
            Apply(d);
            _lastSaved = d;
            HasLoaded = true;
        }

        void Apply(SaveData d)
        {
            var last = new DateTime(d.savedUtcTicks, DateTimeKind.Utc);
            AwayHours = Mathf.Clamp((float)(DateTime.UtcNow - last).TotalHours, 0f, maxAwayHours);
            LastSaveUtc = last;

            // 게임 시계: 비운 만큼 흐른 것으로 (쿨다운·감정·최근 기록이 자연스럽게 끝나도록)
            if (GameClock.I) GameClock.I.Restore(d.gameSeconds + AwayHours * 3600.0 * GameClock.I.TimeScale);

            if (Wallet.I) { Wallet.I.SetSand(d.sand); Wallet.I.SetStars(d.stars); }

            if (Inventory.I)
            {
                var list = new List<Inventory.Entry>();
                foreach (var e in d.inventory)
                {
                    var data = FindFurniture(e.id);
                    if (data && e.count > 0) list.Add(new Inventory.Entry { data = data, count = e.count });
                }
                Inventory.I.Restore(list);
            }

            if (GiftBag.I)
            {
                var list = new List<GiftBag.Entry>();
                foreach (var e in d.gifts)
                {
                    var g = FindGift(e.id);
                    if (g && e.count > 0) list.Add(new GiftBag.Entry { gift = g, count = e.count });
                }
                GiftBag.I.Restore(list);
            }

            RestoreFurniture(d.furniture);

            var theme = RoomTheme.I;
            if (theme) theme.Restore(new Vector3Int(OptionIndex(theme.walls, d.wall), OptionIndex(theme.floors, d.floor), OptionIndex(theme.windows, d.window)));

            _loadedDust = d.dust;
            _loadedSparkle = d.sparkleUntil;
            _loadedPending = d.pendingOffline;
            _loadedAlbum = d.album;
            _loadedDaily = d.daily;
            PrologueDone = d.prologueDone || d.version < 2;
            if (FriendBonds.I) FriendBonds.I.Restore(d.bonds);

            foreach (var cs in d.characters)
            {
                if (cs == null || cs.state == null) continue;
                CharacterController2D c = null;
                foreach (var x in CharacterController2D.All) if (x.config && x.config.id == cs.id) { c = x; break; }
                if (!c) continue;
                var s = cs.state;
                s.discovered = new HashSet<string>(cs.discovered);
                s.cooldowns = new Dictionary<string, double>();
                for (int i = 0; i < cs.cooldownIds.Count && i < cs.cooldownUntil.Count; i++) s.cooldowns[cs.cooldownIds[i]] = cs.cooldownUntil[i];
                s.furnitureUses = new Dictionary<string, int>();
                for (int i = 0; i < cs.furnitureUseIds.Count && i < cs.furnitureUseCounts.Count; i++) s.furnitureUses[cs.furnitureUseIds[i]] = cs.furnitureUseCounts[i];
                if (s.needs == null || s.needs.Length != 4) s.needs = new[] { 70f, 70f, 70f, 70f };
                c.RestoreState(s, cs.hasPosition ? new Vector2(cs.x, cs.y) : (Vector2?)null);
            }
        }

        void RestoreFurniture(List<PlacedFurniture> saved)
        {
            var fm = FurnitureManager.I;
            if (!fm || saved == null) return;
            // 씬에 미리 놓인 가구를 걷어 내고 저장된 배치로 다시 놓는다
            Transform root = DecorateMode.I ? DecorateMode.I.furnitureRoot : null;
            // 씬 가구는 Start에서야 매니저에 등록되기도 하므로 매니저 목록 대신 씬에서 찾는다
            foreach (var f in FindObjectsByType<Furniture>(FindObjectsInactive.Include))
            {
                if (!f) continue;
                if (!root) root = f.transform.parent;
                f.gameObject.SetActive(false);   // 칸을 바로 비운다 (Destroy는 프레임 끝)
                Destroy(f.gameObject);
            }
            foreach (var p in saved)
            {
                var data = FindFurniture(p.id);
                if (!data) { Debug.LogWarning($"[SaveSystem] 모르는 가구 id '{p.id}'"); continue; }
                var go = new GameObject(data.displayName);
                go.SetActive(false);
                if (root) go.transform.SetParent(root);
                go.transform.position = new Vector3(p.x, p.y, 0f);
                go.AddComponent<SpriteRenderer>().sprite = data.sprite;
                var f = go.AddComponent<Furniture>();
                f.data = data;
                if (!string.IsNullOrEmpty(p.instanceId)) f.instanceId = p.instanceId;
                f.SetFlipped(p.flipped);
                go.SetActive(true);   // Awake·OnEnable: 매니저 등록, 칸 점유
            }
        }

        // ---------- 초기화 ----------

        /// <summary>저장을 지우고 처음 상태로 다시 시작한다 (디버그).</summary>
        public void DeleteAndRestart()
        {
            _blocked = true;   // 장면이 바뀌는 사이 저장하지 않게
            foreach (var p in new[] { FilePath, BackupPath, TempPath })
                try { if (File.Exists(p)) File.Delete(p); } catch (Exception e) { Debug.LogWarning($"[SaveSystem] {e.Message}"); }
            PrologueController.FromTitle = !Disabled;   // 새 게임이 되므로 첫날 프롤로그부터 (저장을 끈 테스트에서는 생략)
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex >= 0
                ? SceneManager.GetActiveScene().name : gameObject.scene.name);
        }

        // ---------- id 찾기 ----------

        FurnitureData FindFurniture(string id)
        {
            if (string.IsNullOrEmpty(id) || furnitureCatalog == null) return null;
            foreach (var f in furnitureCatalog) if (f && f.id == id) return f;
            return null;
        }

        GiftData FindGift(string id)
        {
            if (string.IsNullOrEmpty(id) || giftCatalog == null) return null;
            foreach (var g in giftCatalog) if (g && g.id == id) return g;
            return null;
        }

        static string OptionId(RoomTheme.Option[] options, int index) =>
            options != null && index >= 0 && index < options.Length ? options[index].id : null;

        static int OptionIndex(RoomTheme.Option[] options, string id)
        {
            if (options == null || string.IsNullOrEmpty(id)) return 0;
            for (int i = 0; i < options.Length; i++) if (options[i].id == id) return i;
            return 0;
        }
    }
}
