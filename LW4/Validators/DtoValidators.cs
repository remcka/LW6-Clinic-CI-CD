using FluentValidation;
using LW4.Dtos;
using MongoDB.Bson;

namespace LW4.Validators;

internal static class Rules
{
    public const string NamePattern = @"^[A-ZА-ЯІЇЄҐ][a-zа-яіїєґ'’\-]+(\s[A-ZА-ЯІЇЄҐ][a-zа-яіїєґ'’\-]+){1,2}$";

    public static IRuleBuilderOptions<T, string> MustBeObjectId<T>(this IRuleBuilder<T, string> rule, string field) =>
        rule.NotEmpty().WithMessage($"{field} є обов'язковим.")
            .Must(v => ObjectId.TryParse(v, out _)).WithMessage($"{field} має бути коректним ObjectId (24 hex-символи).");
}

public class DoctorDtoValidator<T> : AbstractValidator<T> where T : CreateDoctorDto
{
    public DoctorDtoValidator()
    {
        RuleFor(x => x.FullName).NotEmpty().WithMessage("ПІБ лікаря є обов'язковим.")
            .Matches(Rules.NamePattern).WithMessage("ПІБ має складатися з 2-3 слів із великої літери.");
        RuleFor(x => x.Specialization).IsInEnum();
        RuleFor(x => x.ConsultationFee).InclusiveBetween(100, 10000)
            .WithMessage("Вартість консультації має бути від 100 до 10000 грн.");
        RuleFor(x => x.ShiftStartHour).InclusiveBetween(0, 23);
        RuleFor(x => x.ShiftEndHour).InclusiveBetween(1, 24)
            .GreaterThan(x => x.ShiftStartHour).WithMessage("Кінець зміни має бути пізніше за початок.");
        RuleFor(x => x.WorkingDays).NotEmpty().WithMessage("Вкажіть хоча б один робочий день.");
    }
}
public class CreateDoctorDtoValidator : DoctorDtoValidator<CreateDoctorDto> { }
public class UpdateDoctorDtoValidator : DoctorDtoValidator<UpdateDoctorDto> { }

public class PatientDtoValidator<T> : AbstractValidator<T> where T : CreatePatientDto
{
    public PatientDtoValidator()
    {
        RuleFor(x => x.FullName).NotEmpty().WithMessage("ПІБ пацієнта є обов'язковим.")
            .Matches(Rules.NamePattern).WithMessage("ПІБ: 2-3 слова, кожне з великої літери.");
        RuleFor(x => x.Phone).NotEmpty().Matches(@"^\+380\d{9}$")
            .WithMessage("Формат телефону: +380XXXXXXXXX.");
        RuleFor(x => x.Email).NotEmpty().EmailAddress().WithMessage("Некоректний email.");
        When(x => x.Insurance != null, () =>
        {
            RuleFor(x => x.Insurance!.PolicyNumber).NotEmpty().Matches(@"^[A-Z]{3}-\d{6}$")
                .WithMessage("Номер поліса має формат XXX-123456.");
            RuleFor(x => x.Insurance!.CompanyName).NotEmpty().WithMessage("Вкажіть страхову компанію.");
        });
    }
}
public class CreatePatientDtoValidator : PatientDtoValidator<CreatePatientDto> { }
public class UpdatePatientDtoValidator : PatientDtoValidator<UpdatePatientDto> { }

public class BookAppointmentDtoValidator : AbstractValidator<BookAppointmentDto>
{
    public BookAppointmentDtoValidator()
    {
        RuleFor(x => x.DoctorId).MustBeObjectId("DoctorId");
        RuleFor(x => x.PatientId).MustBeObjectId("PatientId");
        RuleFor(x => x.StartTime)
            .Must(t => (t.Minute == 0 || t.Minute == 30) && t.Second == 0)
            .WithMessage("Слот має починатися рівно о :00 або :30 (тривалість 30 хв).");
    }
}

public class CompleteVisitDtoValidator : AbstractValidator<CompleteVisitDto>
{
    public CompleteVisitDtoValidator()
    {
        RuleFor(x => x.Diagnosis).NotEmpty().WithMessage("Для завершення візиту потрібен діагноз.");
        RuleFor(x => x.TreatmentPlan).NotEmpty().WithMessage("Для завершення візиту потрібен план лікування.");
    }
}

public class RegisterDtoValidator : AbstractValidator<RegisterDto>
{
    public RegisterDtoValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress().WithMessage("Некоректний email.");
        RuleFor(x => x.Password).NotEmpty().MinimumLength(6).WithMessage("Пароль — щонайменше 6 символів.");
        RuleFor(x => x.FullName).NotEmpty();
    }
}

public class LoginDtoValidator : AbstractValidator<LoginDto>
{
    public LoginDtoValidator()
    {
        RuleFor(x => x.Email).NotEmpty();
        RuleFor(x => x.Password).NotEmpty();
    }
}
