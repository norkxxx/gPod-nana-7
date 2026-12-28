using BepInEx;
using HarmonyLib;
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using EFT;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.Trading;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Nana
{
    [BepInPlugin("nork.gpod.nana7", "gPod nana 7", "1.0.1")]
    [BepInDependency("com.SPT.core", BepInDependency.DependencyFlags.HardDependency)]
    public sealed class Plugin : BaseUnityPlugin
    {
        static Plugin app;
        readonly Harmony patches = new Harmony("nork.gpod.client");
        internal string Root => Path.GetDirectoryName(Info.Location);
        internal Deck deck;
        internal Panel panel;
        internal DeviceModel model;
        internal RectTransform anchor;
        static readonly FieldInfo ContextInventory = AccessTools.Field(typeof(ItemUiContext), "_inventoryController");
        Inventory home;
        Player player;
        bool raid;
        string device;
        float nextCheck;
        bool languageError;
        internal void LogMusic(string msg) => Logger.LogInfo(msg);
        internal void Warn(string msg) => Logger.LogWarning(msg);
        internal static bool IsPod(Item item) => item != null && item.StringTemplateId == Pod.Id;
        void Awake()
        {
            app = this;
            try
            {
                deck = new Deck(this);
                panel = new Panel(this);
                model = new DeviceModel(this);
                Hook(typeof(GameWorld), "OnGameStarted", nameof(WorldStarted));
                Hook(typeof(GameWorld), "Dispose", nameof(WorldDisposed), true);
                Hook(typeof(Player), "OnDead", nameof(Death), true);
                Hook(typeof(GUISounds), "PlayMenuBackgroundMusic", nameof(Background));
                Hook(typeof(BattleStancePanel), "Show", nameof(Stance));
                Hook(typeof(ItemUiContext), "ShowContextMenu", nameof(Menu));
                Hook(typeof(InventoryScreen), "Close", nameof(Closed));
                Hook(typeof(Trader), "GetUserItemPrice", nameof(Quote));
                Hook(typeof(Trader), "GetAssortmentPrice", nameof(Basket));
                Hook(typeof(Assortment), "CanPrepareItemToSell", nameof(SameCurrency));
                Hook(typeof(ItemIconCreator), "GetItemIcon", nameof(Icon), true);
                foreach (var m in typeof(ObjectsFactory).GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                {
                    if (!new[] { "CreateItem", "CreateItemAsync", "CreateLootPrefab", "CreateCleanLootPrefab", "CreateCleanLootPrefabAsync" }.Contains(m.Name))
                        continue;
                    if (m.GetParameters().FirstOrDefault()?.ParameterType != typeof(Item))
                        continue;
                    if (m.ReturnType == typeof(GameObject))
                        Install(m, nameof(Visual), false);
                    if (m.ReturnType == typeof(Task<GameObject>))
                        Install(m, nameof(VisualAsync), false);
                }
                Hook(typeof(EFT.AssetsManager.AssetPoolObject), "OnGetFromPool", nameof(ResetModel), true);
                Logger.LogInfo("gPod nana 7 | 1.0.1 | SPT 4.1.x | Auto-scan Music + Presets | 4K face | RU/EN | menu + raid HUD | EFT MusicVolume sync | Direct output");
            }
            catch (Exception e) { Logger.LogError(e); enabled = false; }
        }
        void Hook(Type type, string method, string handler, bool prefix = false)
        {
            var target = AccessTools.Method(type, method);
            if (target == null)
            {
                Logger.LogError("Missing method " + type + "." + method);
                return;
            }
            Install(target, handler, prefix);
        }
        void Install(MethodBase method, string handler, bool prefix)
        {
            try
            {
                var hook = new HarmonyMethod(typeof(Plugin), handler);
                patches.Patch(method, prefix ? hook : null, prefix ? null : hook);
            }
            catch (Exception e) { Logger.LogError("Patch " + handler + " failed: " + e); }
        }
        static void Background(GUISounds __instance)
        {
            if (app && app.enabled && app.deck != null && app.deck.SuppressMusic)
                app.deck.SyncMusic(__instance);
        }
        static void WorldStarted(GameWorld __instance)
        {
            if (app && app.enabled && !(__instance is HideoutGameWorld) && __instance.MainPlayer)
                app.EnterRaid(__instance.MainPlayer);
        }
        static void WorldDisposed(GameWorld __instance)
        {
            if (app && app.raid && !(__instance is HideoutGameWorld) &&
                (!app.player || app.player.GameWorld == __instance || __instance.MainPlayer == app.player))
                app.ResetSession();
        }
        static void Death(Player __instance)
        {
            if (app && app.raid && app.player == __instance)
                app.ResetSession();
        }
        void EnterRaid(Player local)
        {
            if (!local || !local.IsYourPlayer || local is HideoutPlayer || local.GameWorld is HideoutGameWorld)
                return;
            if (raid && player != local)
                ResetSession();
            if (!raid)
                panel?.Close();
            home = null;
            raid = true;
            player = local;
            nextCheck = 0;
        }
        static void Stance(object __instance, Player __0)
        {
            if (!app || !app.enabled || !__0 || !__0.IsYourPlayer || __0 is HideoutPlayer)
                return;
            app.EnterRaid(__0);
            app.anchor = (__instance as Component)?.transform as RectTransform;
        }
        static bool Contains(Item root, string id) => root != null &&
            ItemExtensions.GetAllItems(root).Any(i => i.Id == id && IsPod(i));
        static bool AtHome(Inventory inventory, string id) => inventory != null &&
            (Contains(inventory.Equipment, id) || Contains(inventory.Stash, id));
        bool FindOwner(Item item, object context)
        {
            if (!IsPod(item))
                return false;
            if (raid)
                return Has(item.Id);
            var controller = ContextInventory?.GetValue(context) as InventoryController;
            var owner = (controller as BackEndInventoryController) ?? (item.Owner as BackEndInventoryController);
            var inventory = owner?.Inventory;
            if (AtHome(inventory, item.Id))
            {
                home = inventory;
                return true;
            }
            var world = Object.FindObjectOfType<GameWorld>();
            if (!world || !world.MainPlayer)
                return false;
            if (world.MainPlayer is HideoutPlayer hideout)
            {
                var original = hideout.OriginalInventory?.Inventory;
                if (AtHome(original, item.Id))
                    home = original;
                else if (AtHome(hideout.Inventory, item.Id))
                    home = hideout.Inventory;
                else
                    return false;
                return true;
            }
            EnterRaid(world.MainPlayer);
            return raid && Has(item.Id);
        }
        bool Has(string id)
        {
            if (id == null)
                return false;
            if (!raid)
                return AtHome(home, id);
            return player && player.HealthController != null && player.HealthController.IsAlive && Contains(player.Equipment, id);
        }
        internal bool OwnsDevice() => Has(device);
        void ReadGameLanguage()
        {
            try
            {
                UiText.SetCulture(EFT.LocalizationManager.Instance?.Culture);
                languageError = false;
            }
            catch (Exception ex)
            {
                if (!languageError)
                    Warn("Game language unavailable: " + ex.Message);
                languageError = true;
            }
        }
        static void Menu(object __instance, ItemContext __0)
        {
            if (!app || !app.enabled || __0 == null)
                return;
            try
            {
                var item = __0.Item;
                if (!IsPod(item))
                    return;
                if (!app.FindOwner(item, __instance))
                    return;
                app.ReadGameLanguage();
                var menu = AccessTools.Property(typeof(ItemUiContext), "ContextMenu").GetValue(__instance);
                var buttons = AccessTools.Field(typeof(SimpleContextMenu), "_interactionButtonsContainer").GetValue(menu);
                var add = AccessTools.Method(typeof(InteractionButtonsContainer), "CreateDynamicContextButton");
                Action show = () =>
                {
                    AccessTools.Method(typeof(SimpleContextMenu), "Close").Invoke(menu, null);
                    if (!app.FindOwner(item, __instance))
                        return;
                    if (app.device != item.Id)
                        app.deck.ResetSession();
                    app.device = item.Id;
                    app.panel.Open(app.raid);
                };
                add.Invoke(buttons, new object[] { new DynamicContextInteraction("gPod.Manage", UiText.Manage, show, app.model.Icon) });
            }
            catch (Exception e) { app.Warn("Inventory: " + e); }
        }
        static void Closed()
        {
            if (app)
                app.panel?.Close();
        }
        static void Quote(Trader __instance, Item __0, ref Trader.ItemPrice? __result)
        {
            if (IsPod(__0) && Pod.Prices.ContainsKey(__instance.Id))
                __result = Price(__instance, 1);
        }
        static Trader.ItemPrice Price(Trader t, int count)
        {
            var currency = Pod.Currency(t.Id);
            var rate = 1d;
            if (currency != Pod.Rub)
            {
                var map = t.CurrencyCourses;
                string symbol = currency == Pod.Eur ? "EUR" : "USD";
                if (map == null || (!map.TryGetValue(currency, out rate) && !map.TryGetValue(symbol, out rate)) || rate <= 1)
                    rate = currency == Pod.Eur ? 134 : 121;
            }
            return new Trader.ItemPrice(new MongoID(currency), Pod.Units(Pod.Prices[t.Id], rate) * count);
        }
        static void Basket(Trader __instance, Stash __0, ref Trader.ItemPrice? __result)
        {
            if (__0 == null || !Pod.Prices.ContainsKey(__instance.Id))
                return;
            int n = 0;
            foreach (var item in ItemExtensions.GetAllItems(__0))
            {
                if (item == __0)
                    continue;
                if (!IsPod(item))
                    return;
                n++;
            }
            if (n != 0)
                __result = Price(__instance, n);
        }
        static readonly FieldInfo DealerField = AccessTools.Field(typeof(Assortment), "_traderId");
        static void SameCurrency(Assortment __instance, Item __0, ref bool __result)
        {
            if (!__result || DealerField?.GetValue(__instance) as string != Pod.Skier || __instance.SellingTableGrid == null)
                return;
            bool pod = IsPod(__0);
            if (__instance.SellingTableGrid.Items.Any(i => IsPod(i) != pod))
                __result = false;
        }
        static bool Icon(Item __0, ref IntVec2 __1, ref ItemIcon __result)
        {
            if (!IsPod(__0) || !app || app.model?.Icon == null)
                return true;
            __1 = new IntVec2(1, 1);
            __result = new ItemIcon(0x67070079) { Sprite = app.model.Icon };
            return false;
        }
        static void Visual(Item __0, GameObject __result)
        {
            if (!app || !__result || !IsPod(__0))
                return;
            try
            {
                app.model?.Apply(__result);
            }
            catch (Exception e) { app.Warn("Model: " + e.Message); }
        }
        static void VisualAsync(Item __0, ref Task<GameObject> __result)
        {
            if (IsPod(__0) && __result != null)
                __result = Decorate(__0, __result);
        }
        static async Task<GameObject> Decorate(Item item, Task<GameObject> original)
        {
            var go = await original;
            Visual(item, go);
            return go;
        }
        static void ResetModel(EFT.AssetsManager.AssetPoolObject __instance)
        {
            if (app && app.model != null && app.model.HasChanges)
                app.model.Restore(__instance.gameObject);
        }
        void StopDevice()
        {
            device = null;
            deck?.ResetSession();
            panel?.Close();
        }
        void ResetSession()
        {
            StopDevice();
            raid = false;
            player = null;
            home = null;
            anchor = null;
            nextCheck = 0;
        }
        void OnDisable() => ResetSession();
        void Update()
        {
            deck.Poll();
            if (device == null)
                return;
            if (raid && !player)
            {
                ResetSession();
                return;
            }
            if (!panel.Visible && !deck.Active)
            {
                device = null;
                return;
            }
            if (Time.unscaledTime >= nextCheck)
            {
                if (panel.Visible)
                    ReadGameLanguage();
                nextCheck = Time.unscaledTime + (raid ? .20f : .8f);
                if (!OwnsDevice())
                {
                    StopDevice();
                    return;
                }
            }
            if (panel.Visible && raid && (!player || !player.IsInventoryOpened))
                panel.Close();
            deck.Update();
        }
        void LateUpdate()
        {
            if (deck != null && deck.SuppressMusic)
                deck.SyncMusic();
        }
        void OnGUI()
        {
            if (!enabled || panel == null || device == null)
                return;
            panel.Draw(raid, raid && (!player || player.IsInventoryOpened));
        }
        void OnDestroy()
        {
            ResetSession();
            patches.UnpatchSelf();
            panel?.Dispose();
            deck?.Dispose();
            model?.Dispose();
            if (app == this)
                app = null;
        }
    }
}
