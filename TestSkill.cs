using System;
using System.Collections.Generic;

namespace Test
{
    public static class SkillTree
    {
        public static string DescribeEffects(Dictionary<string, double> effects)
        {
            var parts = new List<string>();
            foreach (var (key, value) in effects)
            {
                parts.Add(key);
            }
            return string.Join(", ", parts);
        }
    }
}
