# Starts the Myrne download server on this PC (port 8080 by default). Stop it with Ctrl+C.
param([int]$Port = 8080, [string]$Dir = "$PSScriptRoot\..\build\release")
dotnet run --project "$PSScriptRoot\MapHost.csproj" -c Release -- --dir (Resolve-Path $Dir).Path --port $Port
