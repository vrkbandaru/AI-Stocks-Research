#!/bin/bash
# ============================================================
# IndiaResearchAI — Local Development Startup Script
# ============================================================
set -e

echo "🚀 Starting IndiaResearchAI Dev Environment"
echo ""

# Check prerequisites
command -v dotnet >/dev/null 2>&1 || { echo "❌ .NET 9 SDK not found. Install from https://dotnet.microsoft.com/download/dotnet/9.0"; exit 1; }
command -v node   >/dev/null 2>&1 || { echo "❌ Node.js not found. Install from https://nodejs.org"; exit 1; }
command -v npm    >/dev/null 2>&1 || { echo "❌ npm not found."; exit 1; }

echo "✅ Prerequisites OK"
echo ""

# Backend
echo "📦 Restoring .NET packages..."
cd backend
dotnet restore IndiaResearchAI.sln
echo "✅ Backend packages restored"
echo ""

# Frontend
echo "📦 Installing Angular packages..."
cd ../frontend
npm install --legacy-peer-deps
echo "✅ Frontend packages installed"
echo ""

echo "============================================================"
echo "✅ Setup complete!"
echo ""
echo "Start the API:      cd backend && dotnet run --project src/IndiaResearchAI.API"
echo "Start the frontend: cd frontend && npm start"
echo ""
echo "API Swagger UI:     http://localhost:5000/swagger"
echo "Angular App:        http://localhost:4200"
echo "============================================================"
