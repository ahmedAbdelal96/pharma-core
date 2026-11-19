# PharmaCore local commands

# Project root
Set-Location "G:\Web\Projects\full projects\pharma-core"

# Run only after pulling or creating a new database migration:
# dotnet dotnet-ef database update

# Terminal 1 - Backend
Set-Location "G:\Web\Projects\full projects\pharma-core"
dotnet run --project "G:\Web\Projects\full projects\pharma-core\backend\src\PharmaCore.Api\PharmaCore.Api.csproj"

# Terminal 2 - Frontend
Set-Location "G:\Web\Projects\full projects\pharma-core\frontend"
npm run dev
