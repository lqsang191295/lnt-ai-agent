@echo off
setlocal
set "LNT_MODEL_DIR=%LOCALAPPDATA%\LntAgentMvp\llm"
if not exist "%LNT_MODEL_DIR%\llama\llama-server.exe" (
    echo llama-server.exe is missing. See README.md.
    exit /b 1
)
if not exist "%LNT_MODEL_DIR%\bge-m3-Q4_K_M.gguf" (
    echo bge-m3-Q4_K_M.gguf is missing. See README.md.
    exit /b 1
)
"%LNT_MODEL_DIR%\llama\llama-server.exe" -m "%LNT_MODEL_DIR%\bge-m3-Q4_K_M.gguf" --alias bge-m3 --host 127.0.0.1 --port 8092 --embedding --pooling cls --ctx-size 4096 --batch-size 2048 --ubatch-size 2048 --threads 3 --n-gpu-layers 0 --no-ui --cors-origins http://127.0.0.1:8092 --no-cors-credentials
exit /b %ERRORLEVEL%
