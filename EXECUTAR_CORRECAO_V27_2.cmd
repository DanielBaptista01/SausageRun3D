@echo off
setlocal
cd /d "%~dp0"
echo SAUSAGE RUN 3D - Correcao CS0400 V27.2
echo Feche o Editor Unity antes de continuar.
echo.
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0Corrigir_CS0400_V27_2.ps1"
echo.
if errorlevel 1 (
  echo ERRO: confira as mensagens acima.
) else (
  echo Concluido. Abra o Unity e confirme que os erros CS0400 sumiram.
)
pause
