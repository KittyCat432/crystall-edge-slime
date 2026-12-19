#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Content.Server._CE.Trade;
using Content.Server._CE.Trade.Components;
using Content.Shared._CE.Currency;
using Content.Shared._CE.DayCycle;
using Content.Shared._CE.EntityEffect;
using Content.Shared._CE.Trade;
using Content.Shared._CE.Trade.Components;
using Content.Shared._CE.Trade.Prototypes;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Mind;
using Content.Shared.Roles;
using Content.Shared.Roles.Components;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._CE;

[TestFixture]
public sealed class CETradeTest
{
    /// <summary>
    /// No order may pay more than the counter itself charges for what it asks, or coins could be printed
    /// by buying and selling back. Barters count as one more way to get items.
    /// Discount carpets are left out on purpose: they sell once per slot a night.
    /// </summary>
    [Test]
    public async Task NoResaleProfit()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entMan = server.EntMan;
        var protoMan = server.ResolveDependency<IPrototypeManager>();

        var map = await pair.CreateTestMap();

        await server.WaitAssertion(() =>
        {
            var trade = entMan.System<CETradeSystem>();
            var offers = protoMan.EnumeratePrototypes<CETradeOfferPrototype>().OrderBy(o => o.ID).ToList();

            // Everything the counter can hand out and what in coins it takes to get it.
            var sources = new List<(string Offer, HashSet<EntityUid> Items, double Price)>();

            foreach (var offer in offers.Where(o => o.Cost.Count == 0))
            {
                sources.Add((offer.ID, Give(offer), trade.GetUnitPrices(offer).Pay));
            }

            var barters = offers.Where(o => o.Cost.Count > 0 && o.Reward.Count > 0).ToList();
            while (barters.RemoveAll(barter =>
                   {
                       if (!TryGetCheapest(barter, out var price, out _))
                           return false;

                       sources.Add((barter.ID, Give(barter), price));
                       return true;
                   }) > 0)
            {
            }

            var holes = new List<string>();
            foreach (var order in offers.Where(o => o.Reward.Count == 0))
            {
                var receive = trade.GetPrices(order).Receive;
                if (TryGetCheapest(order, out var price, out var from) && receive > price)
                    holes.Add($"{order.ID} pays {receive}, its goods cost {price:0.##} ({from})");
            }

            Assert.That(holes, Is.Empty, string.Join('\n', holes));

            // The cheapest way to buy everything the offer asks for, if the counter has it all.
            bool TryGetCheapest(CETradeOfferPrototype offer, out double total, out string from)
            {
                total = 0;
                var used = new List<string>();
                from = string.Empty;

                foreach (var cost in offer.Cost)
                {
                    var best = double.MaxValue;
                    var bestOffer = string.Empty;
                    foreach (var (id, items, price) in sources)
                    {
                        // Share of one purchase that a single fulfilment of the requirement takes.
                        var share = cost.TryGetPieces(protoMan, out _, out var pieces)
                            ? (double) pieces / cost.CountPieces(entMan, items)
                            : cost.CheckRequirement(entMan, protoMan, items) ? 1 : double.PositiveInfinity;

                        if (price * share >= best)
                            continue;

                        best = price * share;
                        bestOffer = id;
                    }

                    if (best == double.MaxValue)
                        return false;

                    total += best;
                    used.Add(bestOffer);
                }

                from = string.Join(", ", used);
                return true;
            }

            HashSet<EntityUid> Give(CETradeOfferPrototype offer)
            {
                var given = new List<EntityUid>();
                foreach (var reward in offer.Reward)
                {
                    reward.Give(entMan, map.MapCoords, given);
                }

                var result = new HashSet<EntityUid>();
                foreach (var uid in given)
                {
                    AddWithContents(uid, result);
                }

                return result;
            }

            void AddWithContents(EntityUid uid, HashSet<EntityUid> result)
            {
                result.Add(uid);
                if (!entMan.TryGetComponent<ContainerManagerComponent>(uid, out var manager))
                    return;

                foreach (var container in manager.Containers.Values)
                {
                    foreach (var contained in container.ContainedEntities)
                    {
                        AddWithContents(contained, result);
                    }
                }
            }
        });

        await pair.CleanReturnAsync();
    }
}
