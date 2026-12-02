namespace LW4.Models;

public enum DoctorSpecialization
{
    Therapist,
    Cardiologist,
    Neurologist,
    Surgeon,
    Dermatologist
}

public enum AppointmentStatus
{
    Scheduled,
    Completed,
    Cancelled,
    NoShow
}

public enum UserRole
{
    User,
    Admin
}
