# EDA Booking System

An Event-Driven Architecture (EDA) booking system built with ASP.NET Core 8, PostgreSQL, and the Outbox Pattern.

## Features

✅ **Event-Driven Architecture** - All state changes published as events  
✅ **Outbox Pattern** - Reliable event publishing with transactional guarantees  
✅ **Idempotency** - Duplicate request protection  
✅ **Event Sourcing** - Complete audit trail of all changes  
✅ **RESTful API** - Clean HTTP endpoints with Swagger documentation  

## Tech Stack

- **Backend**: ASP.NET Core 8.0
- **Database**: PostgreSQL 15
- **ORM**: Entity Framework Core
- **Containerization**: Docker & Docker Compose
- **API Documentation**: Swagger/OpenAPI

## Quick Start

### Prerequisites

- .NET SDK 8.0
- Docker Desktop (with WSL 2 on Windows)
- Python 3.x (for testing)

### 1. Start Database

```bash
docker-compose up -d
```

### 2. Create Database Tables

```bash
Get-Content create-tables.sql | docker exec -i bookings-db psql -U app -d bookings
```

### 3. Run the Backend

```bash
dotnet run
```

The API will be available at:
- **API**: http://localhost:5000
- **Swagger**: http://localhost:5000/swagger

### 4. Run Tests

```bash
python test-api.py
```

## API Endpoints

### Create Booking
```http
POST /bookings
Content-Type: application/json
Idempotency-Key: {unique-key}

{
  "resourceId": "uuid",
  "customerName": "John Doe",
  "customerEmail": "john@example.com",
  "startAt": "2025-12-25T10:00:00Z",
  "endAt": "2025-12-25T12:00:00Z"
}
```

### Cancel Booking
```http
POST /bookings/{bookingId}/cancel
Content-Type: application/json
Idempotency-Key: {unique-key}

{
  "reason": "Customer requested cancellation"
}
```

### Get Booking Timeline
```http
GET /bookings/{bookingId}/timeline
```

## Project Structure

```
eda-booking-system/
├── BookingSystem.Api/
│   ├── Controllers/      # API endpoints
│   ├── Services/         # Business logic
│   ├── Data/             # EF Core DbContext
│   ├── Domain/           # Domain models
│   ├── Outbox/           # Outbox pattern implementation
│   └── Idempotency/      # Idempotency service
├── BookingSystem.Contracts/
│   └── BookingDtos.cs    # API request/response DTOs
├── Migrations/           # EF Core migrations
├── docker-compose.yml    # PostgreSQL container
├── create-tables.sql     # Database schema
├── test-api.py          # Python test script
└── BookingSystem.postman_collection.json
```

## Architecture

See [ARCHITECTURE.md](ARCHITECTURE.md) for detailed diagrams including:
- System architecture
- Domain model
- Event flow diagrams
- Database schema
- Deployment view

See [DIAGRAMS.md](DIAGRAMS.md) for quick visual guides.

## Key Design Patterns

### 1. Outbox Pattern
Ensures reliable event publishing by storing events in the database within the same transaction as business data changes.

### 2. Idempotency
Prevents duplicate operations by caching responses keyed by `Idempotency-Key` header.

### 3. Event Sourcing (Partial)
Maintains complete history of all state changes in the `BookingEvents` table.

## Testing

### Python Script (Recommended)
```bash
python test-api.py
```

### Postman
Import `BookingSystem.postman_collection.json` into Postman.

### Manual Testing
Visit http://localhost:5000/swagger for interactive API documentation.

## Database Management

### View Bookings
```bash
docker exec -it bookings-db psql -U app -d bookings -c "SELECT * FROM \"Bookings\";"
```

### View Events
```bash
docker exec -it bookings-db psql -U app -d bookings -c "SELECT * FROM \"BookingEvents\";"
```

### View Outbox
```bash
docker exec -it bookings-db psql -U app -d bookings -c "SELECT * FROM \"Outbox\";"
```


## Future Enhancements

- [ ] Add actual event bus integration (RabbitMQ/Kafka)
- [ ] Implement read models for queries
- [ ] Add authorization/authentication
- [ ] Resource conflict detection
- [ ] Booking modifications
- [ ] Automated retry logic with exponential backoff
- [ ] Metrics and monitoring
- [ ] Integration tests

## License

MIT


