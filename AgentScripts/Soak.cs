// Soak test for the running prototype (Play mode). Read-only: observes for N seconds, then reports.
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using SandFriends;
using UnityEngine;

float seconds = 300f;
float end = Time.realtimeSinceStartup + seconds;
var all = CharacterController2D.All.ToList();
var counts = all.ToDictionary(c => c, c => new Dictionary<string, int>());
var lastLabel = all.ToDictionary(c => c, c => "");
var lastChange = all.ToDictionary(c => c, c => Time.realtimeSinceStartup);
var lastPos = all.ToDictionary(c => c, c => (Vector2)c.transform.position);
var maxStill = all.ToDictionary(c => c, c => 0f);
int overlapFrames = 0, frames = 0;
float minStillDist = float.MaxValue;
string overlapNote = "";

while (Time.realtimeSinceStartup < end)
{
    frames++;
    float now = Time.realtimeSinceStartup;
    foreach (var c in all)
    {
        string label = c.CurrentPlan.Label + "/" + c.CurrentPhase;
        Vector2 p = c.transform.position;
        if (label != lastLabel[c] || (p - lastPos[c]).sqrMagnitude > 0.0001f)
        {
            if (label != lastLabel[c] && c.CurrentPhase == CharacterController2D.Phase.Interacting)
            {
                var d = counts[c]; d.TryGetValue(c.CurrentPlan.Label, out var n); d[c.CurrentPlan.Label] = n + 1;
            }
            lastLabel[c] = label; lastPos[c] = p; lastChange[c] = now;
        }
        maxStill[c] = Mathf.Max(maxStill[c], now - lastChange[c]);
    }
    for (int i = 0; i < all.Count; i++)
        for (int j = i + 1; j < all.Count; j++)
        {
            var a = all[i]; var b = all[j];
            bool still = a.CurrentPhase != CharacterController2D.Phase.Moving && b.CurrentPhase != CharacterController2D.Phase.Moving;
            if (!still) continue;
            float dist = Vector2.Distance(a.transform.position, b.transform.position);
            minStillDist = Mathf.Min(minStillDist, dist);
            if (dist < 0.5f)
            {
                overlapFrames++;
                if (overlapNote == "") overlapNote = $"{a.config.id}({a.CurrentPlan.Label}) & {b.config.id}({b.CurrentPlan.Label}) at {dist:F2}";
            }
        }
    await Task.Yield();
}

var sb = new StringBuilder();
sb.Append($"observed {seconds}s, {frames} frames\n");
sb.Append($"overlap frames (both still, <0.5u): {overlapFrames} {overlapNote}\n");
sb.Append($"min distance while both still: {minStillDist:F2}\n");
foreach (var c in all)
    sb.Append($"{c.config.id}: longest unchanged {maxStill[c]:F0}s | " +
              string.Join(", ", counts[c].OrderByDescending(kv => kv.Value).Select(kv => $"{kv.Key}×{kv.Value}")) +
              $" | found {c.State.discovered.Count}\n");
return sb.ToString();
