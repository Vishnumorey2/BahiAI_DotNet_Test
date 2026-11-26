# BahiAI - .NET test backend

Fresh .NET-only backend folder for local API testing. It uses the Tally HTTP/XML endpoint on port 9000 and exposes BahiAI API routes on port 8000.

## Included
- ASP.NET Core Web API
- Swagger
- `GET /api/health`
- `GET /api/tally/health`
- `GET /api/tally/companies`
- `GET /api/tally/masters?company=COMPANY&collection=Ledger`
- `POST /api/tally/post`
- `GET /api/documents`
- `POST /api/documents/upload`
- `POST /api/documents/{id}/approve`
- `POST /api/documents/{id}/reject`

## Run (Windows PowerShell)
Install .NET 8 SDK first, then:
```powershell
cd .\src\BahiAI.Api
dotnet restore
dotnet run --urls http://localhost:8000
```
Open Swagger at http://localhost:8000/swagger.

TallyPrime must be running with HTTP/XML integration enabled on `http://localhost:9000`. Change `Tally:BaseUrl` in appsettings.json if needed.

## Important testing note
This is a reconstructed .NET test implementation based on the API contract and implementation details available from our prior work. It is not a byte-for-byte migration of yesterday's exact source. Document OCR/extraction is currently a placeholder; upload, in-memory document state, approval/rejection endpoints are implemented. Tally XML requests should be validated against your local TallyPrime because collection/company XML behavior can vary.
