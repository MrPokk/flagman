# FlagmanDocs — Backend API

Сервис рассылки и подписания документов внутри организации.  
**Стек:** C# · ASP.NET Core 8 · Entity Framework Core · PostgreSQL · JWT · MailKit

---

## Быстрый старт

### Вариант 1 — Docker Compose (рекомендуется)

```bash
docker-compose up --build
```

API будет доступен по адресу: `http://localhost:8080`  
Swagger UI: `http://localhost:8080/swagger`

### Вариант 2 — Локально

1. Установите [.NET 8 SDK](https://dotnet.microsoft.com/download)
2. Установите PostgreSQL и создайте базу `flagman_docs`
3. Отредактируйте строку подключения в `appsettings.json`
4. Запустите:

```bash
cd FlagmanDocs
dotnet ef database update   # применяет миграции
dotnet run
```

---

## Настройка email (Gmail)

В `appsettings.json` укажите:

```json
"Email": {
  "Username": "your-email@gmail.com",
  "Password": "xxxx xxxx xxxx xxxx"   ← App Password из Google Account
}
```

В режиме разработки письма логируются в консоль — настройка не обязательна.

---

## Структура проекта

```
FlagmanDocs/
├── Controllers/
│   ├── AuthController.cs           # Регистрация, вход
│   ├── OrganizationsController.cs  # Организации, приглашения, роли
│   ├── DepartmentsController.cs    # Отделы, участники
│   └── DocumentsController.cs      # Документы, подписание, подтверждение
├── Data/
│   └── AppDbContext.cs             # EF Core контекст
├── DTOs/
│   └── DTOs.cs                     # Request/Response модели
├── Migrations/
│   └── 20250526000000_InitialCreate.cs
├── Models/
│   └── Models.cs                   # Domain-модели
├── Services/
│   ├── JwtService.cs               # Генерация JWT-токенов
│   ├── SignatureService.cs         # SHA-256 подпись по номеру телефона
│   └── EmailService.cs             # Отправка email (MailKit)
├── Program.cs
├── appsettings.json
└── Dockerfile
```

---

## API Reference

### Auth

| Метод | Путь | Описание |
|-------|------|----------|
| POST | `/api/auth/register` | Регистрация |
| POST | `/api/auth/login` | Вход, получение JWT |

**POST /api/auth/register**
```json
{
  "fullName": "Мокроусов Кирилл Васильевич",
  "email": "kirill@example.com",
  "phone": "+79001234567",
  "password": "секретный_пароль"
}
```

**Ответ:**
```json
{
  "token": "eyJhbGci...",
  "userId": 1,
  "fullName": "Мокроусов Кирилл Васильевич",
  "email": "kirill@example.com"
}
```

---

### Organizations

> Все запросы требуют заголовка: `Authorization: Bearer {token}`

| Метод | Путь | Описание |
|-------|------|----------|
| GET | `/api/organizations` | Мои организации |
| POST | `/api/organizations` | Создать организацию |
| GET | `/api/organizations/{id}` | Получить организацию |
| DELETE | `/api/organizations/{id}` | Удалить (только Owner) |
| POST | `/api/organizations/{id}/invite` | Пригласить по email |
| POST | `/api/organizations/accept-invite` | Принять приглашение |
| PUT | `/api/organizations/{id}/members/role` | Изменить роль участника |
| DELETE | `/api/organizations/{id}/members/{userId}` | Удалить участника |

**Роли в организации:** `Owner` · `Admin` · `Employee`

---

### Departments

| Метод | Путь | Описание |
|-------|------|----------|
| GET | `/api/organizations/{orgId}/departments` | Список отделов |
| POST | `/api/organizations/{orgId}/departments` | Создать отдел |
| GET | `/api/organizations/{orgId}/departments/{id}` | Получить отдел |
| DELETE | `/api/organizations/{orgId}/departments/{id}` | Удалить отдел |
| POST | `/api/organizations/{orgId}/departments/{id}/members` | Добавить в отдел |
| DELETE | `/api/organizations/{orgId}/departments/{id}/members/{userId}` | Удалить из отдела |

**Роли в отделе:** `Head` (начальник) · `Employee` (сотрудник)

---

### Documents

| Метод | Путь | Описание |
|-------|------|----------|
| GET | `/api/documents/inbox` | Входящие документы |
| GET | `/api/documents/outbox` | Исходящие документы |
| GET | `/api/documents/{id}` | Получить документ |
| POST | `/api/documents` | Отправить документ |
| POST | `/api/documents/{id}/sign` | Подписать документ |
| POST | `/api/documents/{id}/confirm` | Подтвердить подпись кодом |
| POST | `/api/documents/{id}/revoke` | Отозвать документ |

**POST /api/documents** — отправить конкретному сотруднику:
```json
{
  "title": "Приказ об отпуске",
  "content": "Текст документа...",
  "recipientId": 5
}
```

**POST /api/documents** — отправить всему отделу:
```json
{
  "title": "Инструкция по безопасности",
  "content": "Текст документа...",
  "departmentId": 2
}
```

**POST /api/documents/{id}/sign** — ответ:
```json
{
  "message": "Подпись создана. Код подтверждения отправлен на ваш email.",
  "signatureHash": "a3f9c2..."
}
```

> Подпись генерируется по алгоритму:  
> `SHA-256( phone + ":" + documentId + ":" + salt )`

**POST /api/documents/{id}/confirm**:
```json
{ "confirmationCode": "482951" }
```

---

## Схема БД

```
Users (id, fullName, email*, phone*, passwordHash, createdAt)
Organizations (id, name, description, ownerId→Users, createdAt)
OrganizationMembers (userId→Users, organizationId→Organizations, role, joinedAt)
Invitations (id, email, organizationId→Organizations, token, isAccepted, expiresAt)
Departments (id, name, organizationId→Organizations, createdAt)
DepartmentMembers (userId→Users, departmentId→Departments, role)
Documents (id, title, content, senderId→Users, recipientId→Users?, departmentId→Departments?, status, createdAt)
DocumentSignatures (id, documentId→Documents, userId→Users, signatureHash, confirmationCode, isConfirmed, signedAt)
```

---

## Соответствие отчёту по практике

| Пункт отчёта | Реализован в |
|---|---|
| Проектирование структуры БД | `Models/Models.cs`, `Data/AppDbContext.cs`, миграция |
| Регистрация пользователей | `AuthController.Register` |
| JWT-аутентификация | `Services/JwtService.cs`, `Program.cs` |
| Управление организациями | `OrganizationsController` |
| Приглашение сотрудников по email | `OrganizationsController.Invite` + `EmailService` |
| Управление отделами и ролями | `DepartmentsController` |
| Отправка документов (сотруднику/отделу) | `DocumentsController.Send` |
| Генерация подписи на основе телефона | `Services/SignatureService.GenerateSignature` (SHA-256) |
| Подтверждение подписания через email | `DocumentsController.Sign` + `Confirm` |
| Тестирование API (Postman) | Swagger UI: `/swagger` |
| GitHub / Docker | `Dockerfile`, `docker-compose.yml` |
