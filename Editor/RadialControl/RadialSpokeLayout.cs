#if MA_VRCSDK3_AVATARS

using System.Collections.Generic;
using System.Linq;
using nadena.dev.modular_avatar.core;
using UnityEngine;

namespace nadena.dev.modular_avatar.core.editor
{
    internal static class RadialSpokeLayout
    {
        /// <summary>
        ///     A spoke and the position (0-1) it occupies on the dial's blend parameter.
        /// </summary>
        internal readonly struct Placement
        {
            internal RadialSpoke Spoke { get; }
            internal float Threshold { get; }

            internal Placement(RadialSpoke spoke, float threshold)
            {
                Spoke = spoke;
                Threshold = threshold;
            }
        }

        /// <summary>
        ///     Converts spoke declarations (degrees or list order) into ascending 0-1 blend thresholds.
        ///     When wrapping, the first spoke is repeated at 1.0 so that the dial closes without a seam.
        /// </summary>
        internal static List<Placement> Arrange(IList<RadialSpoke> spokes, bool automaticSpacing, bool wrapAround)
        {
            var result = new List<Placement>();
            if (spokes == null || spokes.Count == 0) return result;

            if (automaticSpacing)
            {
                var count = spokes.Count;
                var denominator = wrapAround && count > 1 ? count : count - 1;

                for (var i = 0; i < count; i++)
                {
                    var threshold = denominator > 0 ? (float)i / denominator : 0f;
                    result.Add(new Placement(spokes[i], threshold));
                }
            }
            else
            {
                foreach (var spoke in spokes)
                {
                    result.Add(new Placement(spoke, Mathf.Repeat(spoke.Angle / 360f, 1f)));
                }

                result = result.OrderBy(p => p.Threshold).ToList();
            }

            if (wrapAround && result.Count > 1)
            {
                result.Add(new Placement(result[0].Spoke, 1f));
            }

            return result;
        }
    }
}

#endif
