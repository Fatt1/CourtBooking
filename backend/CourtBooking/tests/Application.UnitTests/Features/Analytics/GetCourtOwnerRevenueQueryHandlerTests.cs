using Application.UnitTests.Common.Abstractions;
using Application.UnitTests.Common.Builders;
using CourtBooking.Application.Abstractions.Authentication;
using CourtBooking.Application.Abstractions.Authorization;
using CourtBooking.Application.Features.V1.Analytics.Queries.GetCourtOwnerRevenue;
using CourtBooking.Domain.Entities.Events;
using CourtBooking.Domain.Enums;

namespace Application.UnitTests.Features.Analytics;

public sealed class GetCourtOwnerRevenueQueryHandlerTests : BaseHandlerTest
{
    private readonly IBranchAuthorizationService _branchAuth = Substitute.For<IBranchAuthorizationService>();
    private readonly IUserContext _userContext = Substitute.For<IUserContext>();

    [Fact]
    public async Task Handle_WhenOwnerHasEventTicketRevenue_IncludesEventRevenueInBranchBreakdownMatchingTotalNetRevenue()
    {
        // Arrange
        await using TestDbContext context = CreateDbContext();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var ownerId = Guid.NewGuid();
        var otherOwnerId = Guid.NewGuid();
        var playerId = Guid.NewGuid();
        var sportTypeId = Guid.NewGuid();
        var courtId1 = Guid.NewGuid();
        var courtId2 = Guid.NewGuid();
        var serviceId = Guid.NewGuid();

        _userContext.UserId.Returns(ownerId);
        _userContext.IsAuthenticated.Returns(true);

        var branch1 = new BranchBuilder()
            .WithCourtOwnerId(ownerId)
            .WithName("Chi nhánh A")
            .Build();

        var branch2 = new BranchBuilder()
            .WithCourtOwnerId(ownerId)
            .WithName("Chi nhánh B")
            .Build();

        var otherBranch = new BranchBuilder()
            .WithCourtOwnerId(otherOwnerId)
            .WithName("Chi nhánh chủ khác")
            .Build();

        var courtOrder1 = new OrderBuilder()
            .WithBranchId(branch1.Id)
            .WithOrderCode("ORD-B1-001")
            .WithOrderDate(today)
            .WithStatus(OrderStatus.Confirmed)
            .WithCourtAmount(500_000m)
            .WithPayment(500_000m)
            .Build();

        var courtOrder2 = new OrderBuilder()
            .WithBranchId(branch2.Id)
            .WithOrderCode("ORD-B2-001")
            .WithOrderDate(today)
            .WithStatus(OrderStatus.Confirmed)
            .WithCourtAmount(200_000m)
            .WithPayment(200_000m)
            .Build();

        var retailOrder1 = new RetailOrderBuilder()
            .WithBranchId(branch1.Id)
            .WithOrderCode("RO-B1-001")
            .WithOrderDate(today)
            .WithItem(serviceId, quantity: 2, unitPrice: 50_000m)
            .Build();

        var eventOrder1 = new OrderBuilder()
            .WithBranchId(branch1.Id)
            .WithOrderCode("ORD-EVT-001")
            .WithOrderDate(today)
            .WithStatus(OrderStatus.Confirmed)
            .WithDetail(courtId1, today, new TimeOnly(18, 0), new TimeOnly(20, 0), 0m)
            .Build();

        var eventOrder2 = new OrderBuilder()
            .WithBranchId(branch2.Id)
            .WithOrderCode("ORD-EVT-002")
            .WithOrderDate(today)
            .WithStatus(OrderStatus.Confirmed)
            .WithDetail(courtId2, today, new TimeOnly(18, 0), new TimeOnly(20, 0), 0m)
            .Build();

        var otherEventOrder = new OrderBuilder()
            .WithBranchId(otherBranch.Id)
            .WithOrderCode("ORD-EVT-OTHER")
            .WithOrderDate(today)
            .WithStatus(OrderStatus.Confirmed)
            .WithDetail(Guid.NewGuid(), today, new TimeOnly(18, 0), new TimeOnly(20, 0), 0m)
            .Build();

        var event1 = new SportEvent
        {
            Id = Guid.NewGuid(),
            OrderId = eventOrder1.Id,
            Order = eventOrder1,
            SportTypeId = sportTypeId,
            Title = "Giải Pickleball",
            TicketPrice = 150_000m,
            Slots = 10,
            AvailableSlot = 8,
            Status = EventStatus.Open,
            CreatedAt = DateTime.UtcNow
        };

        var event2 = new SportEvent
        {
            Id = Guid.NewGuid(),
            OrderId = eventOrder2.Id,
            Order = eventOrder2,
            SportTypeId = sportTypeId,
            Title = "Giao lưu cầu lông",
            TicketPrice = 100_000m,
            Slots = 10,
            AvailableSlot = 9,
            Status = EventStatus.Open,
            CreatedAt = DateTime.UtcNow
        };

        var otherEvent = new SportEvent
        {
            Id = Guid.NewGuid(),
            OrderId = otherEventOrder.Id,
            Order = otherEventOrder,
            SportTypeId = sportTypeId,
            Title = "Giải chủ khác",
            TicketPrice = 999_000m,
            Slots = 10,
            AvailableSlot = 9,
            Status = EventStatus.Open,
            CreatedAt = DateTime.UtcNow
        };

        var confirmedTicketB1 = new EventTicket
        {
            Id = Guid.NewGuid(),
            EventId = event1.Id,
            Event = event1,
            PlayerId = playerId,
            Quantity = 2,
            Price = 150_000m,
            Status = EventTicketStatus.Confirmed,
            PaymentMethod = PaymentMethod.QrTransfer,
            CreatedAt = DateTime.UtcNow
        };

        var unconfirmedTicketB2 = new EventTicket
        {
            Id = Guid.NewGuid(),
            EventId = event2.Id,
            Event = event2,
            PlayerId = playerId,
            Quantity = 1,
            Price = 100_000m,
            Status = EventTicketStatus.PendingApproval,
            PaymentMethod = PaymentMethod.QrTransfer,
            CreatedAt = DateTime.UtcNow
        };

        var otherOwnerTicket = new EventTicket
        {
            Id = Guid.NewGuid(),
            EventId = otherEvent.Id,
            Event = otherEvent,
            PlayerId = playerId,
            Quantity = 1,
            Price = 999_000m,
            Status = EventTicketStatus.Confirmed,
            PaymentMethod = PaymentMethod.QrTransfer,
            CreatedAt = DateTime.UtcNow
        };

        await context.Branches.AddRangeAsync(branch1, branch2, otherBranch);
        await context.Orders.AddRangeAsync(courtOrder1, courtOrder2, eventOrder1, eventOrder2, otherEventOrder);
        await context.RetailOrders.AddAsync(retailOrder1);
        await context.SportEvents.AddRangeAsync(event1, event2, otherEvent);
        await context.EventTickets.AddRangeAsync(confirmedTicketB1, unconfirmedTicketB2, otherOwnerTicket);
        await context.SaveChangesAsync();

        var handler = new GetCourtOwnerRevenueQueryHandler(context, _branchAuth, _userContext);
        var query = new GetCourtOwnerRevenueQuery(FromDate: today, ToDate: today);

        // Act
        var result = await handler.Handle(query, CancellationToken.None);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.CourtRevenue.ShouldBe(700_000m);
        result.Value.ServiceRevenue.ShouldBe(100_000m);
        result.Value.EventRevenue.ShouldBe(300_000m);
        result.Value.TotalNetRevenue.ShouldBe(1_100_000m);

        result.Value.ByBranch.Count.ShouldBe(2);
        result.Value.ByBranch.Sum(b => b.TotalRevenue).ShouldBe(result.Value.TotalNetRevenue);

        var branch1Dto = result.Value.ByBranch[0];
        branch1Dto.BranchId.ShouldBe(branch1.Id);
        branch1Dto.CourtRevenue.ShouldBe(500_000m);
        branch1Dto.ServiceRevenue.ShouldBe(100_000m);
        branch1Dto.EventRevenue.ShouldBe(300_000m);
        branch1Dto.TotalRevenue.ShouldBe(900_000m);

        var branch2Dto = result.Value.ByBranch[1];
        branch2Dto.BranchId.ShouldBe(branch2.Id);
        branch2Dto.CourtRevenue.ShouldBe(200_000m);
        branch2Dto.ServiceRevenue.ShouldBe(0m);
        branch2Dto.EventRevenue.ShouldBe(0m);
        branch2Dto.TotalRevenue.ShouldBe(200_000m);
    }
}
