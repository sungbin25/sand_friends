// Read-only snapshot of the running prototype (Play mode).
using System.Linq;
using System.Text;
using SandFriends;
using UnityEngine;

var sb = new StringBuilder();
sb.Append($"frame {Time.frameCount} t={Time.time:F1}s clock={GameClock.I.Now:HH:mm}\n");
var all = CharacterController2D.All;
foreach (var c in all)
{
    var s = c.State;
    sb.Append($"{c.config.id,-7} pos=({c.transform.position.x:F2},{c.transform.position.y:F2}) {c.CurrentPhase,-11} {c.CurrentPlan.Label,-12} " +
              $"pose={c.motion.CurrentPose?.name} motion={c.motion.Motion} happy={c.Happiness:F0} needs={string.Join("/", s.needs.Select(n => n.ToString("F0")))} " +
              $"found=[{string.Join(",", s.discovered)}] hist=[{string.Join(",", s.history)}]\n");
}
float minD = float.MaxValue;
for (int i = 0; i < all.Count; i++)
    for (int j = i + 1; j < all.Count; j++)
        minD = Mathf.Min(minD, Vector2.Distance(all[i].transform.position, all[j].transform.position));
sb.Append($"min distance between friends: {minD:F2}\n");
return sb.ToString();
