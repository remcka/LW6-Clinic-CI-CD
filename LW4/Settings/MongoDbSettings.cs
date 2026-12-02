namespace LW4.Settings;

public class MongoDbSettings
{
    public string ConnectionString { get; set; } = string.Empty;
    public string DatabaseName { get; set; } = string.Empty;
    public string DoctorsCollection { get; set; } = "doctors";
    public string PatientsCollection { get; set; } = "patients";
    public string AppointmentsCollection { get; set; } = "appointments";
    public string DoctorSlotsCollection { get; set; } = "doctor_slots";
    public string UsersCollection { get; set; } = "users";
}
