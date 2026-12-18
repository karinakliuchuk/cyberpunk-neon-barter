using CyberpunkNeonBarter.Domain.Entities;
using CyberpunkNeonBarter.Domain.Enums;
using CyberpunkNeonBarter.Infrastructure.Data;
using CyberpunkNeonBarter.Infrastructure.Services.CycleSearch;
using Microsoft.EntityFrameworkCore;
using Xunit;
using Xunit.Abstractions;

namespace CyberpunkNeonBarter.Tests.Services;

public sealed class CycleFinderServiceTests
{
    private readonly ITestOutputHelper _output;

    public CycleFinderServiceTests(ITestOutputHelper output)
    {
        _output = output;
    }

    private static BarterDbContext NewDb(string name)
    {
        var opts = new DbContextOptionsBuilder<BarterDbContext>()
            .UseInMemoryDatabase(name)
            .Options;
        return new BarterDbContext(opts);
    }

    [Fact]
    public async Task Finds_Valid_Triangle()
    {
        await using var db = NewDb(nameof(Finds_Valid_Triangle));

        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        var c = Guid.NewGuid();
        _output.WriteLine($"A={a}, B={b}, C={c}");

        db.Users.AddRange(
            new User { Id = a, Callsign = "A", Contact = "a@x" },
            new User { Id = b, Callsign = "B", Contact = "b@x" },
            new User { Id = c, Callsign = "C", Contact = "c@x" });

        db.Offers.AddRange(
            Offer.Create(a, OfferType.Give, ResourceCategory.Water, 10),
            Offer.Create(a, OfferType.Need, ResourceCategory.Energy, 5),
            Offer.Create(b, OfferType.Give, ResourceCategory.Energy, 5),
            Offer.Create(b, OfferType.Need, ResourceCategory.Food, 7),
            Offer.Create(c, OfferType.Give, ResourceCategory.Food, 7),
            Offer.Create(c, OfferType.Need, ResourceCategory.Water, 10));
        await db.SaveChangesAsync();

        var allOffers = await db.Offers.AsNoTracking().ToListAsync();
        _output.WriteLine($"Всього offers: {allOffers.Count}");
        foreach (var o in allOffers)
            _output.WriteLine($"  {o.Type} {o.Category} qty={o.Quantity} status={o.Status} user={o.UserId}");

        var builder = new GraphBuilder(db);
        var graph = await builder.BuildAsync();
        _output.WriteLine($"Graph: nodes={graph.NodeCount}, edges={graph.EdgeCount}");
        foreach (var e in graph.Edges)
            _output.WriteLine($"  Edge {e.FromUserId} → {e.ToUserId} " +
                              $"(Give {e.GiveOffer.Category}/{e.GiveOffer.Quantity} " +
                              $"→ Need {e.NeedOffer.Category}/{e.NeedOffer.Quantity})");

        var finder = new CycleFinderService(builder, db);
        var cycle = await finder.FindAsync();

        Assert.NotNull(cycle);
        Assert.Equal(3, new[] { cycle!.ParticipantA, cycle.ParticipantB, cycle.ParticipantC }.Distinct().Count());
    }

    [Fact]
    public async Task Returns_Null_When_No_Cycle()
    {
        await using var db = NewDb(nameof(Returns_Null_When_No_Cycle));

        var a = Guid.NewGuid();
        db.Users.Add(new User { Id = a, Callsign = "A", Contact = "a@x" });
        db.Offers.AddRange(
            Offer.Create(a, OfferType.Give, ResourceCategory.Water, 10),
            Offer.Create(a, OfferType.Need, ResourceCategory.Energy, 5));
        await db.SaveChangesAsync();

        var finder = new CycleFinderService(new GraphBuilder(db), db);
        var cycle = await finder.FindAsync();

        Assert.Null(cycle);
    }


    [Fact]
    public async Task Returns_Null_When_Quantity_Does_Not_Match()
    {
        await using var db = NewDb(nameof(Returns_Null_When_Quantity_Does_Not_Match));
        await AddTriangleAsync(db, quantityForNeedA: 11);

        var cycle = await new CycleFinderService(new GraphBuilder(db), db).FindAsync();

        Assert.Null(cycle);
    }

    [Fact]
    public async Task Returns_Null_When_Category_Does_Not_Match()
    {
        await using var db = NewDb(nameof(Returns_Null_When_Category_Does_Not_Match));
        await AddTriangleAsync(db, categoryForNeedA: ResourceCategory.Medicine);

        var cycle = await new CycleFinderService(new GraphBuilder(db), db).FindAsync();

        Assert.Null(cycle);
    }

    [Fact]
    public async Task Returns_Null_When_One_Give_Offer_Is_Not_Active()
    {
        await using var db = NewDb(nameof(Returns_Null_When_One_Give_Offer_Is_Not_Active));
        var offers = await AddTriangleAsync(db);
        offers[0].Status = OfferStatus.Matched;
        await db.SaveChangesAsync();

        var cycle = await new CycleFinderService(new GraphBuilder(db), db).FindAsync();

        Assert.Null(cycle);
    }

    [Fact]
    public async Task Returns_Same_Cycle_When_Search_Is_Repeated_Without_Data_Changes()
    {
        await using var db = NewDb(nameof(Returns_Same_Cycle_When_Search_Is_Repeated_Without_Data_Changes));
        await AddTriangleAsync(db);
        var finder = new CycleFinderService(new GraphBuilder(db), db);

        var first = await finder.FindAsync();
        var second = await finder.FindAsync();

        Assert.NotNull(first);
        Assert.NotNull(second);
        Assert.Equal(
            (first!.ParticipantA, first.ParticipantB, first.ParticipantC),
            (second!.ParticipantA, second.ParticipantB, second.ParticipantC));
        Assert.Equal(
            (first.GiveOfferA, first.GiveOfferB, first.GiveOfferC),
            (second.GiveOfferA, second.GiveOfferB, second.GiveOfferC));
    }

    private static async Task<List<Offer>> AddTriangleAsync(
        BarterDbContext db,
        int quantityForNeedA = 10,
        ResourceCategory categoryForNeedA = ResourceCategory.Water)
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        var c = Guid.NewGuid();

        db.Users.AddRange(
            new User { Id = a, Callsign = "A", Contact = "a@example.test" },
            new User { Id = b, Callsign = "B", Contact = "b@example.test" },
            new User { Id = c, Callsign = "C", Contact = "c@example.test" });

        var offers = new List<Offer>
        {
            Offer.Create(a, OfferType.Give, ResourceCategory.Water, 10),
            Offer.Create(a, OfferType.Need, categoryForNeedA, quantityForNeedA),
            Offer.Create(b, OfferType.Give, ResourceCategory.Energy, 5),
            Offer.Create(b, OfferType.Need, ResourceCategory.Energy, 5),
            Offer.Create(c, OfferType.Give, ResourceCategory.Food, 7),
            Offer.Create(c, OfferType.Need, ResourceCategory.Food, 7)
        };

        // Потреби мають відповідати Give попереднього учасника циклу:
        // A потребує Food від C, B — Water від A, C — Energy від B.
        offers[1].Category = ResourceCategory.Food;
        offers[1].Quantity = 7;
        offers[3].Category = ResourceCategory.Water;
        offers[3].Quantity = 10;
        offers[5].Category = ResourceCategory.Energy;
        offers[5].Quantity = 5;

        // Дозволяємо окремо зламати відповідність для перевірок негативних сценаріїв.
        if (categoryForNeedA != ResourceCategory.Water)
        {
            offers[1].Category = categoryForNeedA;
            offers[1].Quantity = 7;
        }
        else if (quantityForNeedA != 10)
        {
            offers[1].Quantity = quantityForNeedA;
        }

        db.Offers.AddRange(offers);
        await db.SaveChangesAsync();
        return offers;
    }
}
