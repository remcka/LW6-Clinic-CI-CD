# Clinic Appointments API — ЛР6 (CI/CD)

ASP.NET Core 9 Web API (трирівнева архітектура, MongoDB, JWT) з ЛР4 + тести з ЛР5.

* `LW4` — API (деплоїться на Railway через `Dockerfile`)
* `LW4.Tests`, `LW5.Core.Tests` — unit та інтеграційні тести
* `.github/workflows/deploy.yml` — конвеєр: restore → build → test → deploy

Змінні середовища на Railway:

| Змінна | Значення |
|---|---|
| `MongoDbSettings__ConnectionString` | `${{MongoDB.MONGO_URL}}` |
| `MongoDbSettings__DatabaseName` | `ClinicDb` |
| `JwtSettings__SecretKey` | секретний ключ ≥ 32 символи |
| `JwtSettings__Issuer` | `ClinicApi` |
| `JwtSettings__Audience` | `ClinicApiClients` |
| `JwtSettings__AccessTokenMinutes` | `15` |
| `JwtSettings__RefreshTokenDays` | `7` |
| `AllowedHosts` | `*` |
