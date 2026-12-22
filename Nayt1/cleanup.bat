@echo off
cd C:\Users\SERVET G870\source\repos\Nayt1\Nayt1
del /f TaskBase.cs TaskContext.cs TaskPriority.cs TaskResult.cs TaskScheduler.cs TaskState.cs MlGlyphRecognizer.cs PLAN_ML_MIGRATION.md DOCUMENTATION.md 2>nul
rd /s /q Tasks 2>nul
del /f csproj_new.csproj Nayt1_new.csproj Nayt1_temp.csproj test_csproj.csproj backup.csproj 2>nul
dotnet build Nayt1.csproj