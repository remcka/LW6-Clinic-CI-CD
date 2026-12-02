using System.Net;
using System.Net.Http.Json;
using LW4.Dtos;
using LW4.Models;
using MongoDB.Bson;
using MongoDB.Driver;

namespace LW4.Tests.Integration;

/// <summary>Завдання 4. Інтеграційні тести бізнес-ендпоінтів AppointmentsController.</summary>
[Collection(ApiCollection.Name)]
public class AppointmentsApiTests : IntegrationTestBase
{
    public AppointmentsApiTests(ClinicApiFactory factory) : base(factory) { }

    private IMongoCollection<Appointment> AppointmentsInDb => Factory.Database.GetCollection<Appointment>("appointments");
    private IMongoCollection<DoctorSlot> SlotsInDb => Factory.Database.GetCollection<DoctorSlot>("doctor_slots");

    private async Task<(Doctor dermatologist, Patient insured)> SeededAsync()
    {
        var doctor = await Factory.Database.GetCollection<Doctor>("doctors").Find(d => d.FullName == "Бондар Олена Ігорівна").FirstAsync();
        var patient = await Factory.Database.GetCollection<Patient>("patients").Find(p => p.FullName == "Шевченко Марія Петрівна").FirstAsync();
        return (doctor, patient);
    }

    private static DateTime FutureSlot => DateTime.Today.AddDays(3).AddHours(10);

    [Fact]
    public async Task Book_ValidRequest_201_CreatesAppointmentAndBlocksSlot()
    {
        var (doctor, patient) = await SeededAsync();
        var before = await AppointmentsInDb.CountDocumentsAsync(FilterDefinition<Appointment>.Empty);

        var response = await Client.PostAsJsonAsync("/api/appointments/book",
            new BookAppointmentDto { DoctorId = doctor.Id, PatientId = patient.Id, StartTime = FutureSlot }, Json);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var dto = await ReadAsync<AppointmentResponseDto>(response);
        Assert.Equal(AppointmentStatus.Scheduled, dto.Status);
        Assert.Equal(before + 1, await AppointmentsInDb.CountDocumentsAsync(FilterDefinition<Appointment>.Empty));
        Assert.NotNull(await SlotsInDb.Find(s => s.AppointmentId == dto.Id).FirstOrDefaultAsync());
    }

    [Fact]
    public async Task Book_SameSlotTwice_SecondReturns409()
    {
        var (doctor, patient) = await SeededAsync();
        var request = new BookAppointmentDto { DoctorId = doctor.Id, PatientId = patient.Id, StartTime = FutureSlot };
        (await Client.PostAsJsonAsync("/api/appointments/book", request, Json)).EnsureSuccessStatusCode();

        var kovalchuk = await Factory.Database.GetCollection<Patient>("patients").Find(p => p.FullName == "Ковальчук Іван Васильович").FirstAsync();
        request.PatientId = kovalchuk.Id;
        var second = await Client.PostAsJsonAsync("/api/appointments/book", request, Json);

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
    }

    [Fact]
    public async Task Book_SlotNotOnHalfHour_400()
    {
        var (doctor, patient) = await SeededAsync();
        var response = await Client.PostAsJsonAsync("/api/appointments/book",
            new BookAppointmentDto { DoctorId = doctor.Id, PatientId = patient.Id, StartTime = FutureSlot.AddMinutes(15) }, Json);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Book_UnknownDoctor_404()
    {
        var (_, patient) = await SeededAsync();
        var response = await Client.PostAsJsonAsync("/api/appointments/book",
            new BookAppointmentDto { DoctorId = ObjectId.GenerateNewId().ToString(), PatientId = patient.Id, StartTime = FutureSlot }, Json);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task CalculateFee_InsuredPatient_200_And80_20_StoredInDb()
    {
        var (doctor, _) = await SeededAsync();
        var insured = await Factory.Database.GetCollection<Patient>("patients").Find(p => p.FullName == "Ковальчук Іван Васильович").FirstAsync();
        var booked = await ReadAsync<AppointmentResponseDto>(await Client.PostAsJsonAsync("/api/appointments/book",
            new BookAppointmentDto { DoctorId = doctor.Id, PatientId = insured.Id, StartTime = FutureSlot.AddHours(2) }, Json));

        var response = await Client.PostAsync($"/api/appointments/{booked.Id}/calculate-fee", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var fee = await ReadAsync<FeeCalculationResponseDto>(response);
        Assert.Equal(720m, fee.InsuranceCoverage);
        Assert.Equal(180m, fee.PatientToPay);
        var inDb = await AppointmentsInDb.Find(a => a.Id == booked.Id).FirstAsync();
        Assert.Equal(180m, inDb.PatientToPay);
    }

    [Fact]
    public async Task Cancel_UnknownAppointment_404()
    {
        var response = await Client.PostAsync($"/api/appointments/{ObjectId.GenerateNewId()}/cancel", null);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task DoctorStats_ReturnsAggregatedValues_200()
    {
        var (doctor, _) = await SeededAsync();
        var now = DateTime.Now;
        var response = await Client.GetAsync($"/api/appointments/stats/doctor/{doctor.Id}?year={now.Year}&month={now.Month}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var stats = await ReadAsync<DoctorStatsDto>(response);
        Assert.Equal(doctor.Id, stats.DoctorId);
        Assert.InRange(stats.NoShowRatePercent, 0, 100);
    }

    [Fact]
    public async Task DoctorStats_InvalidMonth_400()
    {
        var (doctor, _) = await SeededAsync();
        var response = await Client.GetAsync($"/api/appointments/stats/doctor/{doctor.Id}?year=2026&month=13");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
