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

// 1. ExpenseEditingService                                         
public abstract class ExpenseEditingTestBase
{
    protected readonly Mock<IRepository<Expense>> mockExpenses = new();
    protected readonly Mock<IRepository<Trip>> mockTripsRepo = new();
    protected readonly Mock<IAppLogger> mockLogger = new();
    protected readonly UserSession userSession = new();
    protected readonly TripService tripService;
    protected readonly ExpenseEditingService expenseService;

    /// <summary>Код бронювання у форматі, який розпізнає сервіс.</summary>
    protected static readonly string BookingTail = "[ST-" + new string('a', 32) + "]";

    protected ExpenseEditingTestBase()
    {
        var operations = new ServiceOperations(mockLogger.Object, userSession);
        tripService = new TripService(mockTripsRepo.Object, userSession, operations);
        expenseService = new ExpenseEditingService(mockExpenses.Object, tripService, operations);

        userSession.SignIn(new User { UserId = 1, FirstName = "Марта", Role = "Tourist" });
    }

    /// <summary>Подорож користувача 1: сьогодні … сьогодні + 5 днів.</summary>
    protected void SetupOwnedTrip(int tripId = 1)
    {
        var trip = new Trip
        {
            TripId = tripId,
            UserId = 1,
            Title = "Подорож Львовом",
            City = "Львів",
            StartDate = DateTime.Today,
            EndDate = DateTime.Today.AddDays(5)
        };
        mockTripsRepo.Setup(x => x.FindAsync(tripId)).ReturnsAsync(trip);
    }

    protected Expense SetupExpense(int expenseId = 10, int tripId = 1, string description = "Обід у кафе")
    {
        var expense = new Expense
        {
            TripId = tripId,
            Category = "Їжа",
            Description = description,
            Amount = 100m,
            Date = DateTime.Today
        };
        mockExpenses.Setup(x => x.FindAsync(expenseId)).ReturnsAsync(expense);
        return expense;
    }
}

// 1.1 ЮЗКЕЙС: РЕДАГУВАННЯ ВИТРАТИ (UpdateAsync)
public class ExpenseEditingUpdateTests : ExpenseEditingTestBase
{
    [Fact]
    public async Task Update_ValidData_Succeeds()
    {
        SetupOwnedTrip(1);
        var expense = SetupExpense();
        var date = DateTime.Today.AddDays(2).AddHours(15);

        var result = await expenseService.UpdateAsync(10, "Транспорт", "Таксі до вокзалу", 250m, date);

        Assert.True(result.IsSuccess);
        Assert.Equal("Транспорт", expense.Category);
        Assert.Equal("Таксі до вокзалу", expense.Description);
        Assert.Equal(250m, expense.Amount);
        Assert.Equal(DateTime.Today.AddDays(2), expense.Date);
        Assert.Equal(DateTimeKind.Utc, expense.Date.Kind);
        mockExpenses.Verify(x => x.UpdateAsync(expense), Times.Once);
    }

    [Fact]
    public async Task Update_DateOnTripStartBoundary_Succeeds()
    {
        SetupOwnedTrip(1);
        SetupExpense();

        var result = await expenseService.UpdateAsync(10, "Їжа", "Сніданок", 80m, DateTime.Today);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task Update_DateOnTripEndBoundaryWithMaxLengths_Succeeds()
    {
        SetupOwnedTrip(1);
        var expense = SetupExpense();
        var category = new string('К', 100);
        var description = new string('О', 300);

        var result = await expenseService.UpdateAsync(10, category, description, 80m, DateTime.Today.AddDays(5));

        Assert.True(result.IsSuccess);
        Assert.Equal(category, expense.Category);
        Assert.Equal(description, expense.Description);
    }

    [Fact]
    public async Task Update_BookingCodeNotAtEnd_Succeeds()
    {
        SetupOwnedTrip(1);
        SetupExpense();

        // Регулярний вираз має якір $, тому код усередині опису дозволений.
        var result = await expenseService.UpdateAsync(
            10, "Інше", $"Згадка {BookingTail} у середині тексту", 80m, DateTime.Today.AddDays(1));

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task Update_BookingExpense_ReturnsFailure()
    {
        SetupOwnedTrip(1);
        var expense = SetupExpense(description: $"Бронювання: Готель {BookingTail}");

        var result = await expenseService.UpdateAsync(10, "Житло", "Нова назва", 50m, DateTime.Today);

        Assert.True(result.IsFailure);
        Assert.Equal(
            "Витрату з бронювання не можна редагувати. "
            + "Її можна видалити або скасувати саме бронювання.",
            result.Error);
        Assert.Equal("Їжа", expense.Category);
        mockExpenses.Verify(x => x.UpdateAsync(It.IsAny<Expense>()), Times.Never);
    }

    [Fact]
    public async Task Update_DateAfterTripEnd_ReturnsFailure()
    {
        SetupOwnedTrip(1);
        var expense = SetupExpense();

        var result = await expenseService.UpdateAsync(10, "Їжа", "Обід", 50m, DateTime.Today.AddDays(6));

        Assert.True(result.IsFailure);
        Assert.Equal("Дата витрати повинна бути в межах подорожі.", result.Error);
        Assert.Equal("Обід у кафе", expense.Description);
        mockExpenses.Verify(x => x.UpdateAsync(It.IsAny<Expense>()), Times.Never);
    }
}

// 1.2 ЮЗКЕЙС: ВИДАЛЕННЯ ВИТРАТИ (DeleteAsync)
public class ExpenseEditingDeleteTests : ExpenseEditingTestBase
{
    [Fact]
    public async Task Delete_OwnedExpense_Succeeds()
    {
        SetupOwnedTrip(1);
        var expense = SetupExpense();

        var result = await expenseService.DeleteAsync(10);

        Assert.True(result.IsSuccess);
        mockExpenses.Verify(x => x.DeleteAsync(expense), Times.Once);
    }

    [Fact]
    public async Task Delete_BookingExpense_Succeeds()
    {
        SetupOwnedTrip(1);
        var expense = SetupExpense(description: $"Бронювання: Готель {BookingTail}");

        // Редагувати витрату з бронювання не можна, а видаляти можна.
        var result = await expenseService.DeleteAsync(10);

        Assert.True(result.IsSuccess);
        mockExpenses.Verify(x => x.DeleteAsync(expense), Times.Once);
    }

    [Fact]
    public async Task Delete_TwoDifferentExpenses_DeletesBoth()
    {
        SetupOwnedTrip(1);
        var first = SetupExpense(10);
        var second = SetupExpense(11);

        var result1 = await expenseService.DeleteAsync(10);
        var result2 = await expenseService.DeleteAsync(11);

        Assert.True(result1.IsSuccess);
        Assert.True(result2.IsSuccess);
        mockExpenses.Verify(x => x.DeleteAsync(first), Times.Once);
        mockExpenses.Verify(x => x.DeleteAsync(second), Times.Once);
    }

    [Fact]
    public async Task Delete_ExpenseNotFound_ReturnsFailure()
    {
        mockExpenses.Setup(x => x.FindAsync(404)).ReturnsAsync((Expense?)null);

        var result = await expenseService.DeleteAsync(404);

        Assert.True(result.IsFailure);
        Assert.Equal("Витрату не знайдено.", result.Error);
        mockExpenses.Verify(x => x.DeleteAsync(It.IsAny<Expense>()), Times.Never);
    }

    [Fact]
    public async Task Delete_TripNotOwned_ReturnsFailure()
    {
        SetupExpense(10, tripId: 99);
        mockTripsRepo.Setup(x => x.FindAsync(99)).ReturnsAsync((Trip?)null);

        var result = await expenseService.DeleteAsync(10);

        Assert.True(result.IsFailure);
        mockExpenses.Verify(x => x.DeleteAsync(It.IsAny<Expense>()), Times.Never);
    }
}

// 2. TripCopyService                                                
public abstract class TripCopyTestBase
{
    protected readonly Mock<ITripCopyRepository> mockCopies = new();
    protected readonly Mock<IRepository<ItineraryVisit>> mockVisits = new();
    protected readonly Mock<IRepository<PackingItem>> mockPacking = new();
    protected readonly Mock<IRepository<Place>> mockPlaces = new();
    protected readonly Mock<IRepository<Trip>> mockTripsRepo = new();
    protected readonly Mock<IAppLogger> mockLogger = new();
    protected readonly UserSession userSession = new();
    protected readonly TripService tripService;
    protected readonly TripCopyService copyService;

    protected TripCopyTestBase()
    {
        var operations = new ServiceOperations(mockLogger.Object, userSession);
        tripService = new TripService(mockTripsRepo.Object, userSession, operations);
        copyService = new TripCopyService(
            mockCopies.Object,
            mockVisits.Object,
            mockPacking.Object,
            mockPlaces.Object,
            tripService,
            operations);

        userSession.SignIn(new User { UserId = 1, FirstName = "Марта", Role = "Tourist" });

        SetupVisits();
        SetupPacking();
    }

    protected void SetupOwnedTrip(int tripId = 1)
    {
        var trip = new Trip
        {
            TripId = tripId,
            UserId = 1,
            Title = "Подорож Львовом",
            City = "Львів",
            StartDate = DateTime.Today.AddDays(-10),
            EndDate = DateTime.Today.AddDays(-5),
            Budget = 5000m,
            PeopleCount = 2,
            Interests = "музеї, кава"
        };
        mockTripsRepo.Setup(x => x.FindAsync(tripId)).ReturnsAsync(trip);
    }

    protected void SetupVisits(params ItineraryVisit[] items) =>
        mockVisits
            .Setup(x => x.ListAsync(It.IsAny<System.Linq.Expressions.Expression<Func<ItineraryVisit, bool>>>()))
            .ReturnsAsync(items.ToList());

    protected void SetupPacking(params PackingItem[] items) =>
        mockPacking
            .Setup(x => x.ListAsync(It.IsAny<System.Linq.Expressions.Expression<Func<PackingItem, bool>>>()))
            .ReturnsAsync(items.ToList());

    protected void SetupPlace(int placeId, string name, string status) =>
        mockPlaces.Setup(x => x.FindAsync(placeId))
            .ReturnsAsync(new Place { PlaceId = placeId, Name = name, Status = status });

    protected static ItineraryVisit SourceVisit(int placeId, string notes = "Нотатка") => new()
    {
        TripId = 1,
        PlaceId = placeId,
        PlaceName = "Стара назва",
        VisitAt = DateTime.Today.AddDays(-9).AddHours(10),
        Notes = notes
    };

    private object?[] AddArguments() =>
        mockCopies.Invocations.Single(i => i.Method.Name == "AddAsync").Arguments.ToArray();

    protected List<ItineraryVisit> CopiedVisits() =>
        ((IEnumerable<ItineraryVisit>)AddArguments()[1]!).ToList();

    protected List<PackingItem> CopiedItems() =>
        ((IEnumerable<PackingItem>)AddArguments()[2]!).ToList();

    protected bool CopyWasSaved() =>
        mockCopies.Invocations.Any(i => i.Method.Name == "AddAsync");
}

// 2.1 ЮЗКЕЙС: КОПІЮВАННЯ ПОДОРОЖІ (CopyAsync)
public class TripCopyTests : TripCopyTestBase
{
    [Fact]
    public async Task Copy_ValidData_CopiesFieldsAndShiftsDates()
    {
        SetupOwnedTrip(1);
        var newStart = DateTime.Today.AddDays(30); 

        var result = await copyService.CopyAsync(1, "Львів знову", newStart);

        Assert.True(result.IsSuccess);
        var trip = result.Value!.Trip;
        Assert.Equal("Львів знову", trip.Title);
        Assert.Equal("Львів", trip.City);
        Assert.Equal(1, trip.UserId);
        Assert.Equal(5000m, trip.Budget);
        Assert.Equal(2, trip.PeopleCount);
        Assert.Equal("музеї, кава", trip.Interests);
        Assert.Equal(DateTime.Today.AddDays(30), trip.StartDate);
        Assert.Equal(DateTime.Today.AddDays(35), trip.EndDate);
        Assert.Equal(DateTimeKind.Utc, trip.StartDate.Kind);
        Assert.Equal(DateTimeKind.Utc, trip.EndDate.Kind);
    }

    [Fact]
    public async Task Copy_PublishedAndActivePlaces_AreCopiedWithShiftedTime()
    {
        SetupOwnedTrip(1);
        SetupVisits(SourceVisit(1, "Взяти квитки"), SourceVisit(2));
        SetupPlace(1, "Опера", "Published");
        SetupPlace(2, "Ринок", "Active");

        var result = await copyService.CopyAsync(1, "Копія", DateTime.Today.AddDays(30));

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value!.Visits);
        Assert.Equal(0, result.Value.SkippedVisits);
        var copied = CopiedVisits();
        Assert.Equal(2, copied.Count);
        Assert.Equal("Опера", copied[0].PlaceName);
        Assert.Equal("Взяти квитки", copied[0].Notes);
        Assert.Equal(DateTime.Today.AddDays(-9).AddHours(10).AddDays(40), copied[0].VisitAt);
        Assert.Equal(DateTimeKind.Utc, copied[0].VisitAt.Kind);
    }

    [Fact]
    public async Task Copy_PackingItems_AreCopiedAsNotPacked()
    {
        SetupOwnedTrip(1);
        SetupPacking(
            new PackingItem { TripId = 1, Name = "Паспорт", IsPacked = true },
            new PackingItem { TripId = 1, Name = "Павербанк", IsPacked = true });

        var result = await copyService.CopyAsync(1, "Копія", DateTime.Today.AddDays(30));

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value!.PackingItems);
        var items = CopiedItems();
        Assert.Equal(new[] { "Паспорт", "Павербанк" }, items.Select(x => x.Name).ToArray());
        Assert.All(items, x => Assert.False(x.IsPacked));
    }

    [Fact]
    public async Task Copy_UnavailablePlaces_AreSkipped()
    {
        SetupOwnedTrip(1);
        SetupVisits(SourceVisit(1), SourceVisit(2), SourceVisit(3), SourceVisit(4));
        SetupPlace(1, "Опера", "Published");
        SetupPlace(2, "Закрите місце", "Draft");
        SetupPlace(3, "Архівне місце", "Archived");
        mockPlaces.Setup(x => x.FindAsync(4)).ReturnsAsync((Place?)null);

        var result = await copyService.CopyAsync(1, "Копія", DateTime.Today.AddDays(30));

        Assert.True(result.IsSuccess);
        Assert.Equal(1, result.Value!.Visits);
        Assert.Equal(3, result.Value.SkippedVisits);
        Assert.Single(CopiedVisits());
    }

    [Fact]
    public async Task Copy_EmptyTitle_ReturnsFailure()
    {
        SetupOwnedTrip(1);

        var result = await copyService.CopyAsync(1, "", DateTime.Today.AddDays(10));

        Assert.True(result.IsFailure);
        Assert.False(CopyWasSaved());
    }

    [Fact]
    public async Task Copy_NewStartInThePast_ReturnsFailure()
    {
        SetupOwnedTrip(1);

        var result = await copyService.CopyAsync(1, "Копія", DateTime.Today.AddDays(-1));

        Assert.True(result.IsFailure);
        Assert.Equal("Нова дата початку: від сьогодні до п’яти років наперед.", result.Error);
        Assert.False(CopyWasSaved());
    }
}

// 3. PackingTemplateService                                         
public abstract class PackingTemplateTestBase
{
    protected readonly Mock<IRepository<PackingItem>> mockItems = new();
    protected readonly Mock<IRepository<Trip>> mockTripsRepo = new();
    protected readonly Mock<IAppLogger> mockLogger = new();
    protected readonly UserSession userSession = new();
    protected readonly TripService tripService;
    protected readonly PackingTemplateService packingService;

    protected readonly List<PackingItem> addedItems = new();

    protected PackingTemplateTestBase()
    {
        var operations = new ServiceOperations(mockLogger.Object, userSession);
        tripService = new TripService(mockTripsRepo.Object, userSession, operations);
        packingService = new PackingTemplateService(mockItems.Object, tripService, operations);

        userSession.SignIn(new User { UserId = 1, FirstName = "Марта", Role = "Tourist" });

        SetupExistingItems();
        mockItems.Setup(x => x.AddAsync(It.IsAny<PackingItem>()))
            .Callback<PackingItem>(i => addedItems.Add(i))
            .Returns(Task.CompletedTask);
    }

    protected void SetupOwnedTrip(int tripId = 1)
    {
        var trip = new Trip
        {
            TripId = tripId,
            UserId = 1,
            Title = "Подорож Львовом",
            City = "Львів",
            StartDate = DateTime.Today,
            EndDate = DateTime.Today.AddDays(5)
        };
        mockTripsRepo.Setup(x => x.FindAsync(tripId)).ReturnsAsync(trip);
    }

    protected void SetupExistingItems(params string[] names) =>
        mockItems
            .Setup(x => x.ListAsync(It.IsAny<System.Linq.Expressions.Expression<Func<PackingItem, bool>>>()))
            .ReturnsAsync(names.Select(n => new PackingItem { TripId = 1, Name = n }).ToList());

    protected static PackingTemplate Template(string name) =>
        PackingTemplateService.Templates.Single(x => x.Name == name);
}

// 3.1 ЮЗКЕЙС: ЗАСТОСУВАННЯ ШАБЛОНУ СПИСКУ РЕЧЕЙ (ApplyAsync)
public class PackingTemplateApplyTests : PackingTemplateTestBase
{
    [Fact]
    public async Task Apply_BasicTemplate_AddsAllItems()
    {
        SetupOwnedTrip(1);
        var template = Template("Базовий");

        var result = await packingService.ApplyAsync(1, "Базовий");

        Assert.True(result.IsSuccess);
        Assert.Equal(template.Items.Count, result.Value);
        Assert.Equal(template.Items, addedItems.Select(x => x.Name).ToList());
        Assert.All(addedItems, x => Assert.Equal(1, x.TripId));
    }

    [Fact]
    public async Task Apply_ExistingItems_AreNotDuplicated()
    {
        SetupOwnedTrip(1);
        SetupExistingItems("Паспорт", "Павербанк");
        var template = Template("Базовий");

        var result = await packingService.ApplyAsync(1, "Базовий");

        Assert.True(result.IsSuccess);
        Assert.Equal(template.Items.Count - 2, result.Value);
        Assert.DoesNotContain(addedItems, x => x.Name == "Паспорт" || x.Name == "Павербанк");
    }

    [Fact]
    public async Task Apply_ExistingItemsComparedIgnoringCase_AreNotDuplicated()
    {
        SetupOwnedTrip(1);
        SetupExistingItems("паспорт", "АПТЕЧКА");

        var result = await packingService.ApplyAsync(1, "Базовий");

        Assert.True(result.IsSuccess);
        Assert.Equal(Template("Базовий").Items.Count - 2, result.Value);
    }

    [Fact]
    public async Task Apply_AllItemsAlreadyExist_ReturnsZero()
    {
        SetupOwnedTrip(1);
        SetupExistingItems(Template("Міська прогулянка").Items.ToArray());

        var result = await packingService.ApplyAsync(1, "Міська прогулянка");

        Assert.True(result.IsSuccess);
        Assert.Equal(0, result.Value);
        mockItems.Verify(x => x.AddAsync(It.IsAny<PackingItem>()), Times.Never);
    }

    [Fact]
    public async Task Apply_UnknownTemplate_ReturnsFailure()
    {
        SetupOwnedTrip(1);

        var result = await packingService.ApplyAsync(1, "Неіснуючий шаблон");

        Assert.True(result.IsFailure);
        Assert.Equal("Виберіть шаблон списку.", result.Error);
        mockItems.Verify(x => x.AddAsync(It.IsAny<PackingItem>()), Times.Never);
    }

    [Fact]
    public async Task Apply_TripNotOwned_ReturnsFailure()
    {
        mockTripsRepo.Setup(x => x.FindAsync(99)).ReturnsAsync((Trip?)null);

        var result = await packingService.ApplyAsync(99, "Базовий");

        Assert.True(result.IsFailure);
        mockItems.Verify(x => x.AddAsync(It.IsAny<PackingItem>()), Times.Never);
    }
}

// 4. RecommendationService                                          
public abstract class RecommendationTestBase
{
    protected readonly Mock<IRepository<Place>> mockPlaces = new();
    protected readonly Mock<IRepository<Review>> mockReviews = new();
    protected readonly Mock<IRepository<ItineraryVisit>> mockVisits = new();
    protected readonly Mock<IRepository<Expense>> mockExpenses = new();
    protected readonly Mock<IRepository<Trip>> mockTripsRepo = new();
    protected readonly Mock<IAppLogger> mockLogger = new();
    protected readonly UserSession userSession = new();
    protected readonly TripService tripService;
    protected readonly RecommendationService recommendationService;

    private readonly List<Place> allPlaces = new();
    private readonly List<Review> allReviews = new();
    private readonly List<ItineraryVisit> allVisits = new();
    private readonly List<Expense> allExpenses = new();

    protected RecommendationTestBase()
    {
        var operations = new ServiceOperations(mockLogger.Object, userSession);
        tripService = new TripService(mockTripsRepo.Object, userSession, operations);
        recommendationService = new RecommendationService(
            mockPlaces.Object,
            mockReviews.Object,
            mockVisits.Object,
            mockExpenses.Object,
            tripService,
            operations);

        userSession.SignIn(new User { UserId = 1, FirstName = "Марта", Role = "Tourist" });

        mockPlaces
            .Setup(x => x.ListAsync(It.IsAny<System.Linq.Expressions.Expression<Func<Place, bool>>>()))
            .ReturnsAsync((System.Linq.Expressions.Expression<Func<Place, bool>> p) =>
                allPlaces.Where(p.Compile()).ToList());
        mockReviews
            .Setup(x => x.ListAsync(It.IsAny<System.Linq.Expressions.Expression<Func<Review, bool>>>()))
            .ReturnsAsync((System.Linq.Expressions.Expression<Func<Review, bool>> p) =>
                allReviews.Where(p.Compile()).ToList());
        mockVisits
            .Setup(x => x.ListAsync(It.IsAny<System.Linq.Expressions.Expression<Func<ItineraryVisit, bool>>>()))
            .ReturnsAsync((System.Linq.Expressions.Expression<Func<ItineraryVisit, bool>> p) =>
                allVisits.Where(p.Compile()).ToList());
        mockExpenses
            .Setup(x => x.ListAsync(It.IsAny<System.Linq.Expressions.Expression<Func<Expense, bool>>>()))
            .ReturnsAsync((System.Linq.Expressions.Expression<Func<Expense, bool>> p) =>
                allExpenses.Where(p.Compile()).ToList());
    }

    protected void SetupTrip(decimal budget = 1000m, string city = "Львів", string interests = "", int tripId = 1)
    {
        var trip = new Trip
        {
            TripId = tripId,
            UserId = 1,
            Title = "Подорож Львовом",
            City = city,
            Interests = interests,
            Budget = budget,
            StartDate = DateTime.Today,
            EndDate = DateTime.Today.AddDays(5)
        };
        mockTripsRepo.Setup(x => x.FindAsync(tripId)).ReturnsAsync(trip);
    }

    protected Place AddPlace(int id, string name, decimal price = 100m,
        string? address = "вул. Руська, 1, Львів", string category = "Музей",
        string description = "", string status = "Published")
    {
        var place = new Place
        {
            PlaceId = id,
            Name = name,
            Price = price,
            Address = address,
            Category = category,
            Description = description,
            Status = status
        };
        allPlaces.Add(place);
        return place;
    }

    protected void AddReview(int placeId, int rating) =>
        allReviews.Add(new Review { PlaceId = placeId, Rating = rating });

    protected void AddExpense(decimal amount) =>
        allExpenses.Add(new Expense { TripId = 1, Amount = amount });
}

// 4.1 ЮЗКЕЙС: РЕКОМЕНДАЦІЇ МІСЦЬ (GetAsync)
public class RecommendationTests : RecommendationTestBase
{
    [Fact]
    public async Task Get_PlacesInCityAndBudget_ReturnsWithDefaultReasons()
    {
        SetupTrip(1000m, "Львів");
        AddPlace(1, "Опера", price: 100m);
        AddPlace(2, "Площа Ринок", price: 0m);

        var result = await recommendationService.GetAsync(1);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value!.Count);
        Assert.Equal("У вашому місті та в межах бюджету", result.Value.Single(x => x.PlaceId == 1).Reason);
        Assert.Equal("Безкоштовно у вашому місті", result.Value.Single(x => x.PlaceId == 2).Reason);
    }

    [Fact]
    public async Task Get_InterestsMatched_OrderedByMatchCount()
    {
        SetupTrip(1000m, "Львів", "музей, кава");
        AddPlace(1, "Парк", category: "Парк");
        AddPlace(2, "Кав'ярня", category: "Їжа", description: "Найкраща кава");
        AddPlace(3, "Музей", category: "Культура", description: "Кава і десерти");

        var result = await recommendationService.GetAsync(1);

        Assert.True(result.IsSuccess);
        Assert.Equal(new[] { 3, 2, 1 }, result.Value!.Select(x => x.PlaceId).ToArray());
        Assert.Equal(2, result.Value[0].InterestMatches);
        Assert.Equal("Інтереси: музей, кава", result.Value[0].Reason);
        Assert.Equal(1, result.Value[1].InterestMatches);
        Assert.Equal("Інтереси: кава", result.Value[1].Reason);
    }

    [Fact]
    public async Task Get_Rating_IsAverageRoundedToOneDecimal()
    {
        SetupTrip(1000m, "Львів");
        AddPlace(1, "Без відгуків");
        AddPlace(2, "З відгуками");
        AddReview(2, 5);
        AddReview(2, 4);
        AddReview(2, 4);

        var result = await recommendationService.GetAsync(1);

        Assert.True(result.IsSuccess);
        // Місце з рейтингом іде вище за непорівняне при однакових збігах.
        Assert.Equal(2, result.Value![0].PlaceId);
        Assert.Equal(4.3m, result.Value[0].Rating);
        Assert.Null(result.Value[1].Rating);
    }

    [Fact]
    public async Task Get_MoreThan20Candidates_ReturnsTop20()
    {
        SetupTrip(100000m, "Львів");
        for (int i = 1; i <= 25; i++)
        {
            AddPlace(i, $"Місце {i}", price: i);
        }

        var result = await recommendationService.GetAsync(1);

        Assert.True(result.IsSuccess);
        Assert.Equal(20, result.Value!.Count);
    }

    [Fact]
    public async Task Get_TripNotOwned_ReturnsFailure()
    {
        mockTripsRepo.Setup(x => x.FindAsync(99)).ReturnsAsync((Trip?)null);

        var result = await recommendationService.GetAsync(99);

        Assert.True(result.IsFailure);
        mockPlaces.Verify(
            x => x.ListAsync(It.IsAny<System.Linq.Expressions.Expression<Func<Place, bool>>>()),
            Times.Never);
    }

    [Fact]
    public async Task Get_PlaceMoreExpensiveThanRemainingBudget_IsExcluded()
    {
        SetupTrip(1000m, "Львів");
        AddExpense(900m); // залишок 100
        AddPlace(1, "Рівно в бюджет", price: 100m);
        AddPlace(2, "Задорого", price: 101m);

        var result = await recommendationService.GetAsync(1);

        Assert.True(result.IsSuccess);
        Assert.Equal(new[] { 1 }, result.Value!.Select(x => x.PlaceId).ToArray());
    }
}