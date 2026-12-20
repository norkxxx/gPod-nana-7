using System;
using System.Collections.Generic;

namespace Nana
{
    internal static class Pod
    {
        public const string Id = "6930e705d49f0071a9d00377";
        public const string Name = "gPod nana 7";
        public const string Skier = "58330581ace78e27b8b10cee", Peacekeeper = "5935c25fb3acc3127c3d8cd9";
        public const string Rub = "5449016a4bdc2d6f028b456f", Eur = "569668774bdc2da2298b4568", Usd = "5696686a4bdc2da3298b456a";
        public static readonly Dictionary<string, int> Prices = new Dictionary<string, int>
        {
            ["54cb50c76803fa8b248b4571"] = 48000, // Prapor
            ["54cb57776803fa99248b456e"] = 59500, // Therapist
            ["579dc571d53a0658a154fbec"] = 40000, // Fence
            [Skier] = 63000,
            [Peacekeeper] = 66500,
            ["5a7c2eca46aef81a7ca2145d"] = 70000, // Mechanic
            ["5ac3b934156ae10c4430e83c"] = 52500, // Ragman
            ["5c0647fdd443bc2504c2d371"] = 45000, // Jaeger
            ["6617beeaa9cfa777ca915b7c"] = 55000  // Ref
        };
        public static string Currency(string id) => id == Skier ? Eur : id == Peacekeeper ? Usd : Rub;
        public static int Units(int rubles, double rate) => Math.Max(1, (int)Math.Round(rubles / rate, MidpointRounding.AwayFromZero));
    }
}
