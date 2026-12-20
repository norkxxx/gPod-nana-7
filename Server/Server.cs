using HarmonyLib;
using System.Runtime.CompilerServices;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Generators.Ragfair;
using SPTarkov.Server.Core.Helpers.Profile;
using SPTarkov.Server.Core.Helpers.Commerce;
using SPTarkov.Server.Core.Helpers.Items;
using SPTarkov.Server.Core.Helpers.Traders;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Eft.Inventory;
using SPTarkov.Server.Core.Models.Eft.ItemEvent;
using SPTarkov.Server.Core.Models.Eft.Trade;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Spt.Config;
using SPTarkov.Server.Core.Models.Spt.Mod;
using SPTarkov.Server.Core.Models.Spt.Ragfair;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Services.Commerce;
using SPTarkov.Server.Core.Services.Modding.Custom;
using SPTarkov.Server.Core.Services.Ragfair;
using SPTarkov.Server.Core.Utils;
using SPTarkov.Common.Models.Logging;
using static SPTarkov.Server.Core.Models.Enums.ItemTpl;

namespace Nana;

public record ModMetadata : IModMetadata
{
    public string ModGuid { get; init; } = "nork.gpod.nana7";
    public string Name { get; init; } = Pod.Name;
    public string Author { get; init; } = "Nork";
    public List<string>? Contributors
    {
        get; init;
    }
    public SemanticVersioning.Version Version { get; init; } = new("1.0.0");
    public SemanticVersioning.Range SptVersion { get; init; } = new("=4.1.6");
    public List<string>? Incompatibilities
    {
        get; init;
    }
    public Dictionary<string, SemanticVersioning.Range>? ModDependencies
    {
        get; init;
    }
    public string? Url
    {
        get; init;
    }
    public string License { get; init; } = "All rights reserved";
    public bool HasPrepatcher { get; init; } = false;
}

internal static class Stock
{
    internal static readonly MongoId Id = new(Pod.Id);
    internal static readonly MongoId FenceOffer = new("6930e705d49f0071a9d00378");
    internal static readonly MongoId PkOffer = new("6930e705d49f0071a9d00379");
    internal static readonly MongoId[] FenceCost = [BARTER_WORKING_LCD, BARTER_PORTABLE_POWERBANK, BARTER_BROKEN_GPHONE_SMARTPHONE];
    internal static readonly MongoId[] PkCost = [BARTER_PC_CPU, BARTER_GAS_ANALYZER, BARTER_ELECTRIC_MOTOR];
    internal static void Add(TraderAssort? a, bool fence)
    {
        if (a?.Items == null)
            return;
        var id = fence ? FenceOffer : PkOffer;
        if (a.Items.Any(i => i.Id == id))
            return;
        var cost = fence ? FenceCost : PkCost;
        a.BarterScheme[id] = [cost.Select(x => new BarterScheme { Template = x, Count = 1 }).ToList()];
        a.LoyalLevelItems[id] = 1;
        a.Items.Add(new Item
        {
            Id = id,
            Template = Id,
            ParentId = "hideout",
            SlotId = "hideout",
            Upd = new Upd { UnlimitedCount = false, StackObjectsCount = fence ? 3 : 8 }
        });
    }
    internal static void Loose(Spawnpoint point)
    {
        if (point?.Template?.Items == null || point.ItemDistribution == null || point.Template.IsAlwaysSpawn == true)
            return;
        if (!point.Template.Items.Any(x => x.Template == KEYCARD_TERRAGROUP_LABS_ACCESS))
            return;
        var items = point.Template.Items.ToList();
        if (items.Any(x => x.Template == Id))
            return;
        var key = items.FirstOrDefault(x => x.Template == KEYCARD_TERRAGROUP_LABS_ACCESS)?.ComposedKey;
        if (string.IsNullOrEmpty(key))
            return;
        var dist = point.ItemDistribution.ToList();
        var w = dist.FirstOrDefault(x => x.ComposedKey?.Key == key)?.RelativeProbability;
        if (!(w > 0))
            return;
        var instance = new MongoId();
        items.Add(new SptLootItem { Id = instance, Template = Id, ComposedKey = instance.ToString(), Upd = new Upd { StackObjectsCount = 1 } });
        dist.Add(new LooseLootItemDistribution { ComposedKey = new ComposedKey { Key = instance.ToString() }, RelativeProbability = w });
        point.Template.Items = items;
        point.ItemDistribution = dist;
    }
    internal static void BotBag(Dictionary<MongoId, double>? bag)
    {
        if (bag != null && bag.TryGetValue(KEYCARD_TERRAGROUP_LABS_ACCESS, out var weight) && weight > 0)
            bag.TryAdd(Id, weight);
    }
    internal static void Loot(StaticLootDetails box)
    {
        var rows = box.ItemDistribution?.ToList();
        if (rows == null || rows.Any(r => r.Tpl == Id))
            return;
        var weight = rows.FirstOrDefault(r => r.Tpl == KEYCARD_TERRAGROUP_LABS_ACCESS)?.RelativeProbability;
        if (weight is > 0)
        {
            rows.Add(new ItemDistribution { Tpl = Id, RelativeProbability = weight });
            box.ItemDistribution = rows;
        }
    }
}

[Injectable(TypePriority = OnLoadOrder.Preload + 20)]
public class Registration(CustomItemService custom, TemplateTable db, BotTable bots, LocationTable locations, TradersTable dealers,
    TraderConfig config, RagfairConfig fleaConfig, HandbookHelper rates, InventoryHelper inventory, ItemHelper items, TraderHelper traders,
    HttpResponseUtil http, ISptLogger<Registration> log) : IOnLoad
{
    void EnsureMusicDirectory()
    {
        try
        {
            // The server can be launched from any working directory, including via a shortcut.
            var runtime = new DirectoryInfo(AppContext.BaseDirectory);
            var mod = System.IO.Path.GetDirectoryName(typeof(Registration).Assembly.Location);
            if (!string.IsNullOrEmpty(mod))
            {
                for (var dir = new DirectoryInfo(mod); dir != null; dir = dir.Parent)
                {
                    if (!dir.Name.Equals("SPT_Runtime", StringComparison.OrdinalIgnoreCase))
                        continue;
                    runtime = dir;
                    break;
                }
            }
            var root = runtime.Name.Equals("SPT_Runtime", StringComparison.OrdinalIgnoreCase)
                ? runtime.Parent ?? runtime : runtime;
            var basePath = System.IO.Path.Combine(root.FullName, "BepInEx", "plugins", "gPod");
            var folder = System.IO.Path.Combine(basePath, "Music");
            bool existed = Directory.Exists(folder);
            Directory.CreateDirectory(folder);
            log.Info($"[gPod] Music {(existed ? "ready" : "created")} | {folder}");
            Directory.CreateDirectory(System.IO.Path.Combine(basePath, "Presets"));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException or NotSupportedException or ArgumentException)
        {
            log.Warning($"[gPod] Cannot create local Music or Presets folder. The client will retry. {e.Message}");
        }
    }

    public Task OnLoadAsync(CancellationToken token)
    {
        EnsureMusicDirectory();
        var result = custom.CreateItemFromClone(new NewItemFromCloneDetails
        {
            NewId = Stock.Id,
            NewItemName = "gpod_nana_7",
            ItemTplToClone = BARTER_BROKEN_GPHONE_SMARTPHONE,
            ParentId = db.Items[BARTER_BROKEN_GPHONE_SMARTPHONE].Parent,
            HandbookParentId = "5b47574386f77428ca22b2ef",
            HandbookPriceRoubles = 100000,
            FleaPriceRoubles = 450000,
            AddToHandbook = true,
            AddToFleaPriceDb = true,
            Locales = new Dictionary<string, LocaleDetails>
            {
                ["ru"] = new() { Name = Pod.Name, ShortName = "gPod", Description = "Плеер пережил двух хозяев, три вайпа и стирку в кармане разгрузки. Последний владелец успел поставить «Тихий выход» на повтор. Судя по дырке в его шлеме, припев заглушил шаги.\n\nВ инвентаре нажмите ПКМ по плееру и выберите «Управление»." },
                ["en"] = new() { Name = Pod.Name, ShortName = "gPod", Description = "Survived two owners, three wipes and a spin cycle in a rig pocket. Its last owner put Quiet Exit on repeat. Judging by the hole in his helmet, the chorus drowned out the footsteps.\n\nRight-click in your inventory to open the player." }
            },
            OverrideProperties = new TemplateItemProperties
            {
                Width = 1,
                Height = 1,
                Weight = .031,
                StackMaxSize = 1,
                ExaminedByDefault = true,
                RarityPvE = "Superrare",
                Rarity = LootRarity.Superrare,
                BackgroundColor = "blue",
                CanSellOnRagfair = true,
                DiscardLimit = -1
            }
        });
        if (!result.Success)
            throw new InvalidOperationException(string.Join(", ", result.Errors));
        foreach (var bot in bots.Types.Values)
        {
            var pools = bot?.BotInventory?.Items;
            Stock.BotBag(pools?.Backpack);
            Stock.BotBag(pools?.Pockets);
            Stock.BotBag(pools?.TacticalVest);
        }
        foreach (var loc in locations.GetDictionary().Values)
        {
            loc?.LooseLoot?.AddTransformer(x => { if (x?.Spawnpoints != null) foreach (var p in x.Spawnpoints) Stock.Loose(p); return x; });
            loc?.StaticLoot?.AddTransformer(boxes => { if (boxes != null) foreach (var b in boxes.Values) Stock.Loot(b); return boxes; });
        }
        foreach (var tpl in Pod.Prices.Keys)
        {
            var b = dealers.GetTrader(tpl)?.Base;
            if (b == null)
                continue;
            b.ItemsBuy ??= new ItemBuyData { IdList = [], Category = [] };
            b.ItemsBuy.IdList.Add(Stock.Id);
            b.ItemsBuyProhibited?.IdList?.Remove(Stock.Id);
        }
        fleaConfig.Dynamic.GenerateBaseFleaPrices.ItemTplMultiplierOverride[Stock.Id] = 4.5;
        config.Fence.Blacklist.Add(Stock.Id); // reserve fresh stock for the exchange
        Stock.Add(dealers[Traders.PEACEKEEPER].Assort, false);
        Hooks.Init(rates, inventory, items, traders, http);
        Hooks.Bind(new Harmony("nork.gpod.server.416"));
        log.Info("[gPod] nana 7 registered / SPT 4.1.6");
        return Task.CompletedTask;
    }
}

internal static class Hooks
{
    static HandbookHelper rates = null!;
    static InventoryHelper inventory = null!;
    static ItemHelper items = null!;
    static TraderHelper traders = null!;
    static HttpResponseUtil http = null!;
    static readonly ConditionalWeakTable<ProcessSellTradeRequestData, object> EuroSales = new();
    static int sequence = -1;
    internal static void Init(HandbookHelper h, InventoryHelper i, ItemHelper it, TraderHelper t, HttpResponseUtil u)
        => (rates, inventory, items, traders, http) = (h, i, it, t, u);
    internal static void Bind(Harmony h)
    {
        static HarmonyMethod Patch(string n) => new(typeof(Hooks), n);
        h.Patch(AccessTools.Method(typeof(FenceService), nameof(FenceService.GenerateFenceAssorts)), postfix: Patch(nameof(FenceRefresh)));
        h.Patch(AccessTools.Method(typeof(FenceService), nameof(FenceService.PerformPartialRefresh)), postfix: Patch(nameof(FenceRefresh)));
        h.Patch(AccessTools.Method(typeof(RagfairOfferGenerator), nameof(RagfairOfferGenerator.CreateAndAddFleaOffer)), prefix: Patch(nameof(Flea)));
        h.Patch(AccessTools.Method(typeof(TradeHelper), nameof(TradeHelper.SellItem)), prefix: Patch(nameof(Sale)));
        h.Patch(AccessTools.Method(typeof(PaymentService), nameof(PaymentService.GiveProfileMoney)), prefix: Patch(nameof(Pay)));
    }
    static void FenceRefresh(FenceService __instance) => Stock.Add(__instance.GetMainFenceAssort(), true);
    static double Rate(MongoId tpl) => tpl == Money.ROUBLES ? 1 : Math.Max(1, rates.GetTemplatePrice(tpl));
    internal static void Flea(CreateFleaOfferDetails details)
    {
        if (details.Creator != OfferCreator.FakePlayer || details.Items.Count != 1 || details.Items[0].Template != Stock.Id)
            return;
        int n = (int)((uint)Interlocked.Increment(ref sequence) % 5);
        var cash = n switch
        {
            1 => Money.DOLLARS,
            2 => Money.EUROS,
            _ => Money.ROUBLES
        };
        var price = Pod.Units(Random.Shared.Next(401, 500) * 1000, Rate(cash));
        details.BarterScheme = [new BarterScheme { Template = cash, Count = price }];
        details.Quantity = 1;
        details.SellInOnePiece = false;
        details.Items[0].Upd ??= new Upd();
        details.Items[0].Upd!.StackObjectsCount = 1;
        details.Items[0].Upd!.UnlimitedCount = false;
    }

    // Only the gPod quote is customised. Never change Skier’s global currency.
    static bool Sale(PmcData profileWithItemsToSell, ProcessSellTradeRequestData sellRequest, ItemEventRouterResponse output)
    {
        var list = sellRequest.Items;
        if (list == null || list.Count == 0 || !Pod.Prices.TryGetValue(sellRequest.TransactionId, out var rub))
            return true;
        var ids = list.Select(x => x.Id).ToHashSet();
        int n = profileWithItemsToSell.Inventory?.Items?.Count(x => x.Template == Stock.Id && ids.Contains(x.Id)) ?? 0;
        if (n == 0)
            return true;
        if (n != list.Count)
        {
            if (sellRequest.TransactionId != Traders.SKIER)
                return true;
            http.AppendErrorToOutput(output, "Лыжник принимает gPod отдельно от рублёвых товаров.", BackendErrorCodes.UnknownTradingError);
            return false;
        }
        sellRequest.Price = Pod.Units(rub, Rate(Pod.Currency(sellRequest.TransactionId))) * n;
        if (sellRequest.TransactionId == Traders.SKIER)
            EuroSales.GetOrCreateValue(sellRequest);
        return true;
    }
    static bool Pay(PmcData pmcData, double? amountToSend, ProcessSellTradeRequestData request, ItemEventRouterResponse output, MongoId sessionID)
    {
        if (request.TransactionId != Traders.SKIER || !EuroSales.Remove(request))
            return true;
        var cash = new Item { Id = new MongoId(), Template = Money.EUROS, Upd = new Upd { StackObjectsCount = amountToSend } };
        inventory.AddItemsToStash(sessionID, new AddItemsDirectRequest
        {
            ItemsWithModsToAdd = items.SplitStackIntoSeparateItems(cash),
            FoundInRaid = false,
            UseSortingTable = true,
            Callback = null
        }, pmcData, output);
        if (output.Warnings?.Count is not > 0)
        {
            pmcData.TradersInfo![Traders.SKIER].SalesSum += rates.InRoubles(amountToSend ?? 0, Money.EUROS);
            traders.LevelUp(Traders.SKIER, pmcData);
        }
        return false;
    }
}

[Injectable(TypePriority = OnLoadOrder.PostLoad + 5)]
public class Supply(TemplateTable db, FenceService fence, RagfairOfferService market, RagfairOfferGenerator generator, TimeUtil clock) : IOnLoad
{
    public Task OnLoadAsync(CancellationToken token)
    {
        db.Prices[Stock.Id] = 450000; // SPT 4.1.6 adds generated prices to the custom price set on registration.
        Stock.Add(fence.GetMainFenceAssort(), true);
        var count = market.GetOffersOfType(Stock.Id)?.Count(x => x.CreatedBy == OfferCreator.FakePlayer) ?? 0;
        for (var i = count; i < 5; i++)
            generator.CreateAndAddFleaOffer(new CreateFleaOfferDetails
            {
                Creator = OfferCreator.FakePlayer,
                UserId = new MongoId(),
                Time = clock.GetTimeStamp(),
                Items = [new Item { Id = new MongoId(), Template = Stock.Id, Upd = new Upd { StackObjectsCount = 1, SpawnedInSession = true } }],
                BarterScheme = [new BarterScheme { Template = Money.ROUBLES, Count = 450000 }],
                Quantity = 1,
                LoyalLevel = 1,
                SellInOnePiece = false
            });
        return Task.CompletedTask;
    }
}
