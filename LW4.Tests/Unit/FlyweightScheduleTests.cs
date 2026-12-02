using LW4.Exceptions;
using LW4.Models;
using LW4.Repositories;
using LW4.Scheduling;
using LW4.Services;
using Moq;

namespace LW4.Tests.Unit;

/// <summary>ЛР8, Завдання 3: тести Flyweight (фабрика шаблонів і генерація розкладу).</summary>
public class FlyweightScheduleTests
{
    // Понеділок, 7 грудня 2026
    private static readonly DateTime Monday = new(2026, 12, 7);

    private static Doctor Doc(string id, DoctorSpecialization s, decimal fee, int from = 9, int to = 17) => new()
    {
        Id = id, FullName = $"Лікар {id}", Specialization = s, ConsultationFee = fee,
        ShiftStartHour = from, ShiftEndHour = to, IsActive = true
    };

    private static (ScheduleService Service, SlotTemplateFactory Factory) Create(List<Doctor> doctors, params DoctorSlot[] booked)
    {
        var docRepo = new Mock<IDoctorRepository>();
        docRepo.Setup(r => r.GetActiveAsync()).ReturnsAsync(doctors);
        foreach (var d in doctors) docRepo.Setup(r => r.GetByIdAsync(d.Id)).ReturnsAsync(d);
        var slotRepo = new Mock<IDoctorSlotRepository>();
        slotRepo.Setup(r => r.GetByDoctorAsync(It.IsAny<string>()))
            .ReturnsAsync((string id) => booked.Where(b => b.DoctorId == id).ToList());
        var factory = new SlotTemplateFactory();
        return (new ScheduleService(docRepo.Object, slotRepo.Object, factory), factory);
    }

    [Fact]
    public void Factory_SameKey_ReturnsSameInstance()
    {
        var f = new SlotTemplateFactory();
        var a = f.GetTemplate(DoctorSpecialization.Therapist, 800);
        var b = f.GetTemplate(DoctorSpecialization.Therapist, 800);

        Assert.Same(a, b);
        Assert.Equal(1, f.TemplatesCount);
        Assert.Equal(2, f.Requests);
        Assert.Equal(1, f.CacheHits);
    }

    [Theory]
    [InlineData(DoctorSpecialization.Therapist, 900)]
    [InlineData(DoctorSpecialization.Cardiologist, 800)]
    public void Factory_DifferentSpecializationOrFee_CreatesNewTemplate(DoctorSpecialization s, decimal fee)
    {
        var f = new SlotTemplateFactory();
        var a = f.GetTemplate(DoctorSpecialization.Therapist, 800);
        var b = f.GetTemplate(s, fee);

        Assert.NotSame(a, b);
        Assert.Equal(2, f.TemplatesCount);
    }

    [Fact]
    public void Template_HoldsIntrinsicState_AndRendersExtrinsic()
    {
        var t = new SlotTemplateFactory().GetTemplate(DoctorSpecialization.Cardiologist, 1200);
        Assert.Equal("Cardiologist:1200", t.Key);
        Assert.Equal(30, t.DurationMinutes);
        Assert.Contains("кардіолог", t.Title);

        var text = t.Render("Коваль А. В.", Monday.AddHours(10), booked: true);
        Assert.Contains("10:00–10:30", text);
        Assert.Contains("Коваль", text);
        Assert.Contains("зайнято", text);
    }

    [Fact]
    public async Task Schedule_ManySlots_ShareFewTemplates()
    {
        // 3 терапевти з однаковою ціною + 1 кардіолог → 2 шаблони на всі слоти
        var (service, factory) = Create(new()
        {
            Doc("d1", DoctorSpecialization.Therapist, 800), Doc("d2", DoctorSpecialization.Therapist, 800),
            Doc("d3", DoctorSpecialization.Therapist, 800), Doc("d4", DoctorSpecialization.Cardiologist, 1200)
        });

        var r = await service.GetScheduleAsync(Monday, 5, null);

        Assert.Equal(4 * 5 * 16, r.Slots.Count);       // 4 лікарі × 5 робочих днів × 16 слотів (9:00–17:00)
        Assert.Equal(2, r.Templates.Count);
        Assert.Equal(2, factory.TemplatesCount);
        Assert.Equal(2, r.Stats.FactoryCacheHits);      // d2, d3 отримали вже наявний шаблон
        Assert.True(r.Stats.EstimatedBytesWithFlyweight < r.Stats.EstimatedBytesWithoutFlyweight);
        Assert.True(r.Stats.MemorySavedPercent > 50);
    }

    [Fact]
    public async Task Schedule_SkipsNonWorkingDays_AndMarksBookedSlots()
    {
        var d = Doc("d1", DoctorSpecialization.Surgeon, 1000);           // Пн–Пт за замовчуванням
        var booked = new DoctorSlot { DoctorId = "d1", StartTime = Monday.AddHours(10) };
        var (service, _) = Create(new() { d }, booked);

        var r = await service.GetScheduleAsync(Monday, 7, "d1");          // Пн..Нд

        Assert.Equal(5 * 16, r.Slots.Count);
        Assert.DoesNotContain(r.Slots, s => s.Start.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday);
        Assert.Single(r.Slots, s => s.Booked);
        Assert.True(r.Slots.Single(s => s.Booked).Start == Monday.AddHours(10));
        Assert.All(r.Slots, s => Assert.Equal("Surgeon:1000", s.TemplateKey));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(32)]
    public async Task Schedule_InvalidDays_ThrowsBadRequest(int days)
    {
        var (service, _) = Create(new());
        await Assert.ThrowsAsync<BadRequestException>(() => service.GetScheduleAsync(Monday, days, null));
    }

    [Fact]
    public async Task Schedule_UnknownDoctor_ThrowsNotFound()
    {
        var (service, _) = Create(new());
        await Assert.ThrowsAsync<NotFoundException>(() => service.GetScheduleAsync(Monday, 1, "000000000000000000000000"));
    }
}
