using System.Net;
using System.Net.Http.Json;
using LW4.Dtos;
using LW4.Models;
using MongoDB.Bson;
using MongoDB.Driver;

namespace LW4.Tests.Integration;

/// <summary>
/// Завдання 4. Інтеграційні тести DoctorsController:
/// HttpClient → Controller → Service → Repository → MongoDB (Mongo2Go).
/// </summary>
[Collection(ApiCollection.Name)]
public class DoctorsApiTests : IntegrationTestBase
{
    public DoctorsApiTests(ClinicApiFactory factory) : base(factory) { }

    private IMongoCollection<Doctor> DoctorsInDb => Factory.Database.GetCollection<Doctor>("doctors");

    private static CreateDoctorDto ValidDoctor() => new()
    {
        FullName = "Ткаченко Ірина Сергіївна",
        Specialization = DoctorSpecialization.Surgeon,
        ConsultationFee = 1200,
        ShiftStartHour = 9,
        ShiftEndHour = 18,
        WorkingDays = new() { DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday }
    };

    // ---------- GET ----------

    [Fact]
    public async Task GetAll_ReturnsSeededDoctors_200()
    {
        var response = await Client.GetAsync("/api/doctors");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var doctors = await ReadAsync<List<DoctorResponseDto>>(response);
        Assert.Equal(4, doctors.Count);
        Assert.Contains(doctors, d => d.FullName == "Бондар Олена Ігорівна");
    }

    [Fact]
    public async Task GetById_ExistingDoctor_200()
    {
        var existing = await DoctorsInDb.Find(d => d.FullName == "Коваль Андрій Васильович").FirstAsync();

        var response = await Client.GetAsync($"/api/doctors/{existing.Id}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var dto = await ReadAsync<DoctorResponseDto>(response);
        Assert.Equal(DoctorSpecialization.Cardiologist, dto.Specialization);
    }

    [Fact]
    public async Task GetById_UnknownDoctor_404()
    {
        var response = await Client.GetAsync($"/api/doctors/{ObjectId.GenerateNewId()}");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task GetAll_WithoutToken_401()
    {
        using var anonymous = Factory.CreateClient();
        var response = await anonymous.GetAsync("/api/doctors");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // ---------- POST ----------

    [Fact]
    public async Task Create_ValidDoctor_201_AndDocumentStoredInDb()
    {
        var response = await Client.PostAsJsonAsync("/api/doctors", ValidDoctor(), Json);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await ReadAsync<DoctorResponseDto>(response);
        Assert.NotNull(response.Headers.Location);

        var inDb = await DoctorsInDb.Find(d => d.Id == created.Id).FirstOrDefaultAsync();
        Assert.NotNull(inDb);
        Assert.Equal(1200m, inDb.ConsultationFee);
        Assert.Equal(5, await DoctorsInDb.CountDocumentsAsync(FilterDefinition<Doctor>.Empty));
    }

    [Theory]
    [InlineData("", 1200)]                          // порожнє ПІБ
    [InlineData("ткаченко ірина", 1200)]            // з малої літери
    [InlineData("Ткаченко Ірина Сергіївна", 50)]    // вартість < 100
    public async Task Create_InvalidDoctor_400_AndNothingStored(string fullName, decimal fee)
    {
        var dto = ValidDoctor();
        dto.FullName = fullName;
        dto.ConsultationFee = fee;

        var response = await Client.PostAsJsonAsync("/api/doctors", dto, Json);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(4, await DoctorsInDb.CountDocumentsAsync(FilterDefinition<Doctor>.Empty));
    }

    // ---------- PUT ----------

    [Fact]
    public async Task Update_ExistingDoctor_200_AndDocumentChangedInDb()
    {
        var existing = await DoctorsInDb.Find(d => d.FullName == "Мельник Петро Олексійович").FirstAsync();
        var dto = new UpdateDoctorDto
        {
            FullName = existing.FullName, Specialization = existing.Specialization,
            ConsultationFee = 950, ShiftStartHour = 10, ShiftEndHour = 18,
            WorkingDays = existing.WorkingDays, IsActive = true
        };

        var response = await Client.PutAsJsonAsync($"/api/doctors/{existing.Id}", dto, Json);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var inDb = await DoctorsInDb.Find(d => d.Id == existing.Id).FirstAsync();
        Assert.Equal(950m, inDb.ConsultationFee);
        Assert.Equal(10, inDb.ShiftStartHour);
    }

    [Fact]
    public async Task Update_UnknownDoctor_404()
    {
        var response = await Client.PutAsJsonAsync($"/api/doctors/{ObjectId.GenerateNewId()}", new UpdateDoctorDto
        {
            FullName = "Петренко Олег", Specialization = DoctorSpecialization.Therapist, ConsultationFee = 500
        }, Json);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Update_InvalidShift_400()
    {
        var existing = await DoctorsInDb.Find(d => d.FullName == "Мельник Петро Олексійович").FirstAsync();
        var response = await Client.PutAsJsonAsync($"/api/doctors/{existing.Id}", new UpdateDoctorDto
        {
            FullName = existing.FullName, Specialization = existing.Specialization, ConsultationFee = 800,
            ShiftStartHour = 18, ShiftEndHour = 9   // кінець раніше за початок
        }, Json);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var inDb = await DoctorsInDb.Find(d => d.Id == existing.Id).FirstAsync();
        Assert.Equal(9, inDb.ShiftStartHour); // документ не змінився
    }

    // ---------- DELETE ----------

    [Fact]
    public async Task Delete_DoctorWithoutBookings_204_AndDocumentRemoved()
    {
        var existing = await DoctorsInDb.Find(d => d.FullName == "Коваль Андрій Васильович").FirstAsync();

        var response = await Client.DeleteAsync($"/api/doctors/{existing.Id}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Null(await DoctorsInDb.Find(d => d.Id == existing.Id).FirstOrDefaultAsync());
    }

    [Fact]
    public async Task Delete_UnknownDoctor_404()
    {
        var response = await Client.DeleteAsync($"/api/doctors/{ObjectId.GenerateNewId()}");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
