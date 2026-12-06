// 배경음: 플레이어가 저절로 생김, 곡 3개(스트리밍·스테레오), 타이틀=bgm_title, 낮=bgm_day·저녁/밤=bgm_night, 시간대가 바뀌면 겹쳐 넘김,
// 곡 끝 전에 처음부터 다시(겹쳐 넘김), 배경음 크기·끄기.
using System; using System.Collections.Generic; using System.Linq; using System.Threading.Tasks;
using UnityEngine; using SandFriends;
var log = new List<string>(); int pass = 0, fail = 0;
void Check(string name, bool ok, string detail = "") { if (ok) pass++; else fail++; log.Add($"{(ok ? "PASS" : "FAIL")} {name} {detail}"); }
async Task Frames(int n) { int t = Time.frameCount + n; await Wait.Until(() => Time.frameCount >= t); }
async Task Secs(float s) { float end = Time.realtimeSinceStartup + s; while (Time.realtimeSinceStartup < end) await Frames(1); }
await Wait.Until(() => Application.isPlaying && DayCycle.I && FriendInteractions.I && Time.frameCount > 20);
await Secs(1f);
var fi = FriendInteractions.I; bool autoWas = fi.autoStart; fi.autoStart = false; fi.Cancel();
float bgmWas = GameSettings.Bgm; bool muteWas = GameSettings.BgmMuted;
GameSettings.BgmMuted = false; if (GameSettings.Bgm <= 0f) GameSettings.Bgm = 0.8f;
var day = DayCycle.I; var clock = GameClock.I; float offWas = clock.hourOffset;
void Hour(float h) { var n = clock.Now; clock.hourOffset += h - (n.Hour + n.Minute / 60f); day.Tick(true); }
var mp = MusicPlayer.I;
AudioSource Loud() => mp.GetComponents<AudioSource>().Where(s => s.isPlaying).OrderByDescending(s => s.volume).FirstOrDefault();
try
{
    Check("player exists and survives scenes", mp && mp.gameObject.scene.name == "DontDestroyOnLoad");
    var clips = Resources.LoadAll<AudioClip>("BGM");
    Check("three songs, streaming stereo", clips.Length == 3 && clips.All(c => c.loadType == AudioClipLoadType.Streaming && c.channels == 2 && c.length > 50f), string.Join(",", clips.Select(c => $"{c.name}:{c.loadType}:{c.length:0}")));

    Hour(13f); await Secs(4f);
    Check("midday plays bgm_day", mp.Current == "bgm_day" && Loud() && Loud().clip.name == "bgm_day" && Loud().volume > 0.05f, $"{mp.Current} vol={Loud()?.volume:0.00}");
    Hour(day.phaseStart[(int)DayPhase.Evening] + 0.2f); await Secs(1.5f);
    Check("evening switches to bgm_night with a crossfade", mp.Current == "bgm_night" && mp.Audible == 2, $"{mp.Current} audible={mp.Audible}");
    await Secs(3f);
    Check("crossfade ends with one song", mp.Audible == 1 && Loud().clip.name == "bgm_night", $"audible={mp.Audible}");
    Hour(day.phaseStart[(int)DayPhase.Night] + 0.2f); await Secs(1f);
    Check("night keeps bgm_night (no restart)", mp.Current == "bgm_night" && mp.Audible == 1);
    Hour(day.phaseStart[(int)DayPhase.Dawn] + 0.2f); await Secs(1f);
    Check("dawn back to bgm_day", mp.Current == "bgm_day");
    await Secs(3.5f);

    // 곡 끝 → 처음부터 겹쳐 넘기기
    var src = Loud(); int loops = mp.Loops;
    src.time = src.clip.length - 8f; await Secs(1.6f);
    Check("near the end it restarts from the top", mp.Loops == loops + 1 && mp.Audible == 2, $"loops={mp.Loops} audible={mp.Audible}");
    var fresh = mp.GetComponents<AudioSource>().Where(s => s.isPlaying).OrderBy(s => s.time).First();
    Check("new copy starts near 0", fresh.time < 3f && fresh.clip.name == "bgm_day", $"t={fresh.time:0.0}");
    await Secs(4f);
    Check("old copy fades out", mp.Audible == 1, $"audible={mp.Audible}");

    // 크기·끄기
    float v1 = Loud().volume; GameSettings.Bgm = 0.4f; await Frames(3);
    Check("volume follows setting", Loud().volume < v1 * 0.8f, $"{v1:0.00}->{Loud().volume:0.00}");
    GameSettings.BgmMuted = true; await Frames(3);
    Check("muted: silent", mp.GetComponents<AudioSource>().All(s => !s.isPlaying || s.volume == 0f));
}
finally
{
    GameSettings.Bgm = bgmWas; GameSettings.BgmMuted = muteWas;
    clock.hourOffset = offWas; day.Tick(true);
    fi.autoStart = autoWas;
}
return $"pass={pass} fail={fail}\n" + string.Join("\n", log);
