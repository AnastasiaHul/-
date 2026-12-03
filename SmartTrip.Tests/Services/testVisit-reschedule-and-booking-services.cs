using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Xunit;
using Moq;
using SmartTrip.Application.Common;
using SmartTrip.Application.Contracts;
using SmartTrip.Application.Services;
using SmartTrip.Domain.Entities;

namespace SmartTrip.Tests.Services;

public abstract class BookingManagementTestBase
{
    protected readonly Mock<ITrainReservationRepository> mockTrains = new();
    protected readonly Mock<IAccommodationReservationRepository> mockHousing = new();
    protected readonly Mock<ICarReservationRepository> mockCars = new();
    protected readonly Mock<IExcursionReservationRepository> mockExcursions = new();
    protected readonly Mock<IRepository<TrainDeparture>> mockDepartures = new();
    protected readonly Mock<IRepository<Accommodation>> mockAccommodations = new();
    protected readonly Mock<IRepository<RentalCar>> mockRentalCars = new();
    protected readonly Mock<IRepository<ExcursionSession>> mockSessions = new();
    protected readonly Mock<IRepository<Expense>> mockExpenses = new();
    protected readonly Mock<IBookingCancellationRepository> mockCancellations = new();
    protected readonly Mock<IRepository<Trip>> mockTripsRepo = new();
    protected readonly Mock<IAppLogger> mockLogger = new();
    protected readonly UserSession userSession = new();
    protected readonly TripService tripService;
    protected readonly BookingManagementService bookingService;

    /// <summary>Усі витрати, додані сервісом через AddAsync.</summary>
    protected readonly List<Expense> addedExpenses = new();

    protected BookingManagementTestBase()
    {
        var operations = new ServiceOperations(mockLogger.Object, userSession);
        tripService = new TripService(mockTripsRepo.Object, userSession, operations);

        bookingService = new BookingManagementService(
            tripService,
            operations,
            mockTrains.Object,
            mockHousing.Object,
            mockCars.Object,
            mockExcursions.Object,
            mockDepartures.Object,
            mockAccommodations.Object,
            mockRentalCars.Object,
            mockSessions.Object,
            mockExpenses.Object,
            mockCancellations.Object);

        userSession.SignIn(new User { UserId = 1, FirstName = "Марта", Role = "Tourist" });

        // За замовчуванням бронювань і витрат немає.
        mockTrains.Setup(x => x.ListForTripAsync(It.IsAny<int>())).ReturnsAsync(new List<TrainReservation>());
        mockHousing.Setup(x => x.ListForTripAsync(It.IsAny<int>())).ReturnsAsync(new List<AccommodationReservation>());
        mockCars.Setup(x => x.ListForTripAsync(It.IsAny<int>())).ReturnsAsync(new List<CarReservation>());
        mockExcursions.Setup(x => x.ListForTripAsync(It.IsAny<int>())).ReturnsAsync(new List<ExcursionReservation>());
        SetupExpenses();

        mockExpenses.Setup(x => x.AddAsync(It.IsAny<Expense>()))
            .Callback<Expense>(e => addedExpenses.Add(e))
            .ReturnsAsync((Expense e) => e);
    }

    /// <summary>Подорож користувача 1: сьогодні … сьогодні + 10 днів.</summary>
    protected void SetupOwnedTrip(int tripId = 1)
    {
        var trip = new Trip
        {
            TripId = tripId,
            UserId = 1,
            Title = "Подорож Львовом",
            City = "Львів",
            StartDate = DateTime.Today,
            EndDate = DateTime.Today.AddDays(10)
        };
        mockTripsRepo.Setup(x => x.FindAsync(tripId)).ReturnsAsync(trip);
    }

    protected void SetupExpenses(params string[] existingDescriptions)
    {
        var list = existingDescriptions
            .Select(d => new Expense { TripId = 1, Description = d })
            .ToList();
        mockExpenses
            .Setup(x => x.ListAsync(It.IsAny<System.Linq.Expressions.Expression<Func<Expense, bool>>>()))
            .ReturnsAsync(list);
    }

    protected void AddTrain(int id, string code, decimal price, string status, DateTime departureAt,
        string number = "043Л", string from = "Львів", string to = "Київ", int wagon = 5, int seat = 12)
    {
        mockDepartures.Setup(x => x.FindAsync(100 + id)).ReturnsAsync(new TrainDeparture
        {
            TrainDepartureId = 100 + id,
            TrainNumber = number,
            DepartureCity = from,
            ArrivalCity = to,
            DepartureAt = departureAt
        });
        var current = mockTrains.Object.ListForTripAsync(1).Result.ToList();
        current.Add(new TrainReservation
        {
            TrainReservationId = id,
            TrainDepartureId = 100 + id,
            BookingCode = code,
            WagonNumber = wagon,
            SeatNumber = seat,
            TotalPrice = price,
            Status = status,
            CreatedAt = DateTime.Now
        });
        mockTrains.Setup(x => x.ListForTripAsync(1)).ReturnsAsync(current);
    }

    protected void AddHousing(int id, string code, decimal price, string status, DateTime checkIn,
        string name = "Готель Дністер")
    {
        mockAccommodations.Setup(x => x.FindAsync(200 + id))
            .ReturnsAsync(new Accommodation { AccommodationId = 200 + id, Name = name });
        var current = mockHousing.Object.ListForTripAsync(1).Result.ToList();
        current.Add(new AccommodationReservation
        {
            AccommodationReservationId = id,
            AccommodationId = 200 + id,
            BookingCode = code,
            CheckIn = checkIn,
            TotalPrice = price,
            Status = status
        });
        mockHousing.Setup(x => x.ListForTripAsync(1)).ReturnsAsync(current);
    }

    protected void AddCar(int id, string code, decimal price, string status, DateTime pickup)
    {
        mockRentalCars.Setup(x => x.FindAsync(300 + id))
            .ReturnsAsync(new RentalCar { RentalCarId = 300 + id, Brand = "Skoda", Model = "Octavia" });
        var current = mockCars.Object.ListForTripAsync(1).Result.ToList();
        current.Add(new CarReservation
        {
            CarReservationId = id,
            RentalCarId = 300 + id,
            BookingCode = code,
            PickupDate = pickup,
            TotalPrice = price,
            Status = status
        });
        mockCars.Setup(x => x.ListForTripAsync(1)).ReturnsAsync(current);
    }

    protected void AddExcursion(int id, string code, decimal price, string status, DateTime startsAt,
        string title = "Підземелля Львова")
    {
        mockSessions.Setup(x => x.FindAsync(400 + id))
            .ReturnsAsync(new ExcursionSession { ExcursionSessionId = 400 + id, Title = title, StartsAt = startsAt });
        var current = mockExcursions.Object.ListForTripAsync(1).Result.ToList();
        current.Add(new ExcursionReservation
        {
            ExcursionReservationId = id,
            ExcursionSessionId = 400 + id,
            BookingCode = code,
            TotalPrice = price,
            Status = status,
            CreatedAt = DateTime.Now
        });
        mockExcursions.Setup(x => x.ListForTripAsync(1)).ReturnsAsync(current);
    }
}

// ==========================================
// 1. ЮЗКЕЙС: СПИСОК БРОНЮВАНЬ (ListAsync)
// ==========================================
public class BookingManagementListTests : BookingManagementTestBase
{
    // Позитивні (4)
    [Fact]
    public async Task List_TrainBooking_MapsTitleAndStatus()
    {
        SetupOwnedTrip(1);
        AddTrain(1, "TR-001", 450m, "Confirmed", DateTime.Now.AddDays(3));

        var result = await bookingService.ListAsync(1);

        Assert.True(result.IsSuccess);
        var booking = Assert.Single(result.Value!);
        Assert.Equal(BookingKind.Train, booking.Kind);
        Assert.Equal("Потяг 043Л, Львів — Київ, вагон 5, місце 12", booking.Title);
        Assert.Equal("Потяг", booking.KindName);
        Assert.Equal("Підтверджено", booking.StatusName);
        Assert.True(booking.CanCancel);
    }

    [Fact]
    public async Task List_AllFourKinds_OrderedByStartsAt()
    {
        SetupOwnedTrip(1);
        AddExcursion(1, "EX-001", 100m, "Confirmed", DateTime.Now.AddDays(4));
        AddCar(1, "CR-001", 900m, "Confirmed", DateTime.Now.AddDays(1));
        AddTrain(1, "TR-001", 450m, "Confirmed", DateTime.Now.AddDays(3));
        AddHousing(1, "HS-001", 3000m, "Confirmed", DateTime.Now.AddDays(2));

        var result = await bookingService.ListAsync(1);

        Assert.True(result.IsSuccess);
        Assert.Equal(
            new[] { BookingKind.Car, BookingKind.Housing, BookingKind.Train, BookingKind.Excursion },
            result.Value!.Select(x => x.Kind).ToArray());
    }

    [Fact]
    public async Task List_ExpenseWithMarker_SetsInExpenses()
    {
        SetupOwnedTrip(1);
        AddHousing(1, "HS-001", 3000m, "Confirmed", DateTime.Now.AddDays(2));
        AddHousing(2, "HS-002", 2000m, "Confirmed", DateTime.Now.AddDays(3));
        SetupExpenses("Бронювання: Готель Дністер [HS-001]");

        var result = await bookingService.ListAsync(1);

        Assert.True(result.IsSuccess);
        var first = result.Value!.Single(x => x.Code == "HS-001");
        var second = result.Value!.Single(x => x.Code == "HS-002");
        Assert.True(first.InExpenses);
        Assert.Equal("Так", first.ExpenseState);
        Assert.False(second.InExpenses);
        Assert.Equal("Ні", second.ExpenseState);
    }

    [Fact]
    public async Task List_HousingCheckInTomorrow_CanCancel_ButToday_CannotCancel()
    {
        SetupOwnedTrip(1);
        AddHousing(1, "HS-001", 3000m, "Confirmed", DateTime.Now.AddDays(1));
        AddHousing(2, "HS-002", 2000m, "Confirmed", DateTime.Now);

        var result = await bookingService.ListAsync(1);

        Assert.True(result.IsSuccess);
        Assert.True(result.Value!.Single(x => x.Code == "HS-001").CanCancel);
        Assert.False(result.Value!.Single(x => x.Code == "HS-002").CanCancel);
    }

    // Негативні (2)
    [Fact]
    public async Task List_WhenTripNotOwned_ReturnsFailure()
    {
        mockTripsRepo.Setup(x => x.FindAsync(99)).ReturnsAsync((Trip?)null);

        var result = await bookingService.ListAsync(99);

        Assert.True(result.IsFailure);
        mockTrains.Verify(x => x.ListForTripAsync(It.IsAny<int>()), Times.Never);
    }

    [Fact]
    public async Task List_CancelledOrStartedBooking_CannotBeCancelled()
    {
        SetupOwnedTrip(1);
        AddTrain(1, "TR-001", 450m, "Cancelled", DateTime.Now.AddDays(3));
        AddTrain(2, "TR-002", 450m, "Confirmed", DateTime.Now.AddDays(-1));

        var result = await bookingService.ListAsync(1);

        Assert.True(result.IsSuccess);
        var cancelled = result.Value!.Single(x => x.Code == "TR-001");
        var started = result.Value!.Single(x => x.Code == "TR-002");
        Assert.Equal("Скасовано", cancelled.StatusName);
        Assert.False(cancelled.CanCancel);
        Assert.True(started.IsConfirmed);
        Assert.False(started.CanCancel);
    }
}

// ==========================================
// 2. ЮЗКЕЙС: СКАСУВАННЯ БРОНЮВАННЯ (CancelAsync)
// ==========================================
public class BookingManagementCancelTests : BookingManagementTestBase
{
    // Позитивні (4)
    [Fact]
    public async Task Cancel_FutureTrain_Succeeds()
    {
        SetupOwnedTrip(1);
        AddTrain(1, "TR-001", 450m, "Confirmed", DateTime.Now.AddDays(3));
        mockCancellations.Setup(x => x.TryCancelAsync(BookingKind.Train, 1, 1, "[TR-001]")).ReturnsAsync(true);

        var result = await bookingService.CancelAsync(1, BookingKind.Train, 1);

        Assert.True(result.IsSuccess);
        mockCancellations.Verify(x => x.TryCancelAsync(BookingKind.Train, 1, 1, "[TR-001]"), Times.Once);
    }

    [Fact]
    public async Task Cancel_HousingStartingTomorrow_Succeeds()
    {
        SetupOwnedTrip(1);
        AddHousing(1, "HS-001", 3000m, "Confirmed", DateTime.Now.AddDays(1));
        mockCancellations.Setup(x => x.TryCancelAsync(BookingKind.Housing, 1, 1, "[HS-001]")).ReturnsAsync(true);

        var result = await bookingService.CancelAsync(1, BookingKind.Housing, 1);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task Cancel_FutureCar_Succeeds()
    {
        SetupOwnedTrip(1);
        AddCar(1, "CR-001", 900m, "Confirmed", DateTime.Now.AddDays(5));
        mockCancellations.Setup(x => x.TryCancelAsync(BookingKind.Car, 1, 1, "[CR-001]")).ReturnsAsync(true);

        var result = await bookingService.CancelAsync(1, BookingKind.Car, 1);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task Cancel_FutureExcursion_Succeeds()
    {
        SetupOwnedTrip(1);
        AddExcursion(1, "EX-001", 100m, "Confirmed", DateTime.Now.AddHours(5));
        mockCancellations.Setup(x => x.TryCancelAsync(BookingKind.Excursion, 1, 1, "[EX-001]")).ReturnsAsync(true);

        var result = await bookingService.CancelAsync(1, BookingKind.Excursion, 1);

        Assert.True(result.IsSuccess);
    }

    // Негативні (5)
    [Fact]
    public async Task Cancel_WhenTripNotOwned_ReturnsFailure()
    {
        mockTripsRepo.Setup(x => x.FindAsync(99)).ReturnsAsync((Trip?)null);

        var result = await bookingService.CancelAsync(99, BookingKind.Train, 1);

        Assert.True(result.IsFailure);
        mockCancellations.Verify(
            x => x.TryCancelAsync(It.IsAny<BookingKind>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<string>()),
            Times.Never);
    }

    [Fact]
    public async Task Cancel_BookingNotFound_ReturnsFailure()
    {
        SetupOwnedTrip(1);
        AddTrain(1, "TR-001", 450m, "Confirmed", DateTime.Now.AddDays(3));

        var result = await bookingService.CancelAsync(1, BookingKind.Train, 777);

        Assert.True(result.IsFailure);
        Assert.Equal("Бронювання не знайдено у цій подорожі.", result.Error);
    }

    [Fact]
    public async Task Cancel_AlreadyCancelled_ReturnsFailure()
    {
        SetupOwnedTrip(1);
        AddTrain(1, "TR-001", 450m, "Cancelled", DateTime.Now.AddDays(3));

        var result = await bookingService.CancelAsync(1, BookingKind.Train, 1);

        Assert.True(result.IsFailure);
        Assert.Equal("Це бронювання вже скасоване.", result.Error);
    }

    [Fact]
    public async Task Cancel_AlreadyStarted_ReturnsFailure()
    {
        SetupOwnedTrip(1);
        AddTrain(1, "TR-001", 450m, "Confirmed", DateTime.Now.AddDays(-1));

        var result = await bookingService.CancelAsync(1, BookingKind.Train, 1);

        Assert.True(result.IsFailure);
        Assert.Equal(
            "Скасувати можна лише бронювання, яке ще не почалося. "
            + "Житло та авто — не пізніше ніж за день до початку.",
            result.Error);
    }

    [Fact]
    public async Task Cancel_RepositoryReturnsFalse_ReturnsStateChangedFailure()
    {
        SetupOwnedTrip(1);
        AddTrain(1, "TR-001", 450m, "Confirmed", DateTime.Now.AddDays(3));
        mockCancellations
            .Setup(x => x.TryCancelAsync(It.IsAny<BookingKind>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<string>()))
            .ReturnsAsync(false);

        var result = await bookingService.CancelAsync(1, BookingKind.Train, 1);

        Assert.True(result.IsFailure);
        Assert.Equal("Стан бронювання вже змінився. Оновіть список.", result.Error);
    }
}

// ==========================================
// 3. ЮЗКЕЙС: ДОДАВАННЯ БРОНЮВАНЬ ДО ВИТРАТ (AddToExpensesAsync)
// ==========================================
public class BookingManagementAddToExpensesTests : BookingManagementTestBase
{
    // Позитивні (4)
    [Fact]
    public async Task AddToExpenses_ConfirmedBookings_AddsExpensesWithCategories()
    {
        SetupOwnedTrip(1);
        AddTrain(1, "TR-001", 450m, "Confirmed", DateTime.Now.AddDays(2));
        AddHousing(1, "HS-001", 3000m, "Confirmed", DateTime.Now.AddDays(3));
        AddCar(1, "CR-001", 900m, "Confirmed", DateTime.Now.AddDays(4));
        AddExcursion(1, "EX-001", 100m, "Confirmed", DateTime.Now.AddDays(5));

        var result = await bookingService.AddToExpensesAsync(1);

        Assert.True(result.IsSuccess);
        Assert.Equal(4, result.Value);
        Assert.Equal(4, addedExpenses.Count);
        Assert.Equal("Транспорт", addedExpenses.Single(x => x.Description.EndsWith("[TR-001]")).Category);
        Assert.Equal("Житло", addedExpenses.Single(x => x.Description.EndsWith("[HS-001]")).Category);
        Assert.Equal("Оренда авто", addedExpenses.Single(x => x.Description.EndsWith("[CR-001]")).Category);
        Assert.Equal("Екскурсії", addedExpenses.Single(x => x.Description.EndsWith("[EX-001]")).Category);
    }

    [Fact]
    public async Task AddToExpenses_BuildsDescriptionAmountAndTripId()
    {
        SetupOwnedTrip(1);
        AddHousing(1, "HS-001", 3000m, "Confirmed", DateTime.Now.AddDays(3));

        var result = await bookingService.AddToExpensesAsync(1);

        Assert.True(result.IsSuccess);
        var expense = Assert.Single(addedExpenses);
        Assert.Equal(1, expense.TripId);
        Assert.Equal(3000m, expense.Amount);
        Assert.Equal("Бронювання: Готель Дністер [HS-001]", expense.Description);
        Assert.Equal(DateTimeKind.Utc, expense.Date.Kind);
    }

    [Fact]
    public async Task AddToExpenses_DateOutsideTrip_IsClampedToTripBounds()
    {
        SetupOwnedTrip(1); // сьогодні … сьогодні + 10
        AddTrain(1, "TR-001", 450m, "Confirmed", DateTime.Now.AddDays(30));
        AddExcursion(1, "EX-001", 100m, "Confirmed", DateTime.Now.AddDays(-5));

        var result = await bookingService.AddToExpensesAsync(1);

        Assert.True(result.IsSuccess);
        Assert.Equal(DateTime.Today.AddDays(10), addedExpenses.Single(x => x.Description.EndsWith("[TR-001]")).Date);
        Assert.Equal(DateTime.Today, addedExpenses.Single(x => x.Description.EndsWith("[EX-001]")).Date);
    }

    [Fact]
    public async Task AddToExpenses_LongTitle_IsTruncatedTo220Chars()
    {
        SetupOwnedTrip(1);
        var longName = new string('Я', 300);
        AddHousing(1, "HS-001", 3000m, "Confirmed", DateTime.Now.AddDays(3), longName);

        var result = await bookingService.AddToExpensesAsync(1);

        Assert.True(result.IsSuccess);
        var expense = Assert.Single(addedExpenses);
        Assert.Equal($"Бронювання: {new string('Я', 220)} [HS-001]", expense.Description);
    }

    // Негативні (3)
    [Fact]
    public async Task AddToExpenses_WhenTripNotOwned_ReturnsFailure()
    {
        mockTripsRepo.Setup(x => x.FindAsync(99)).ReturnsAsync((Trip?)null);

        var result = await bookingService.AddToExpensesAsync(99);

        Assert.True(result.IsFailure);
        mockExpenses.Verify(x => x.AddAsync(It.IsAny<Expense>()), Times.Never);
    }

    [Fact]
    public async Task AddToExpenses_AlreadyInExpenses_DoesNotCreateDuplicates()
    {
        SetupOwnedTrip(1);
        AddTrain(1, "TR-001", 450m, "Confirmed", DateTime.Now.AddDays(2));
        SetupExpenses("Бронювання: Потяг 043Л, Львів — Київ, вагон 5, місце 12 [TR-001]");

        var result = await bookingService.AddToExpensesAsync(1);

        Assert.True(result.IsSuccess);
        Assert.Equal(0, result.Value);
        mockExpenses.Verify(x => x.AddAsync(It.IsAny<Expense>()), Times.Never);
    }

    [Fact]
    public async Task AddToExpenses_CancelledOrFreeBookings_AreSkipped()
    {
        SetupOwnedTrip(1);
        AddTrain(1, "TR-001", 450m, "Cancelled", DateTime.Now.AddDays(2));
        AddCar(1, "CR-001", 0m, "Confirmed", DateTime.Now.AddDays(4));

        var result = await bookingService.AddToExpensesAsync(1);

        Assert.True(result.IsSuccess);
        Assert.Equal(0, result.Value);
        Assert.Empty(addedExpenses);
    }
}