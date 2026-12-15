@echo off
setlocal
set "LNT_MODEL_DIR=%LOCALAPPDATA%\LntAgentMvp\llm"
if not exist "%LNT_MODEL_DIR%\llama\llama-server.exe" (
    echo llama-server.exe is missing. See README.md.
    exit /b 1
)
if not exist "%LNT_MODEL_DIR%\Qwen3-1.7B-Q8_0.gguf" (
    echo Qwen3-1.7B-Q8_0.gguf is missing. See README.md.
    exit /b 1
)
"%LNT_MODEL_DIR%\llama\llama-server.exe" -m "%LNT_MODEL_DIR%\Qwen3-1.7B-Q8_0.gguf" --alias lnt-qwen --host 127.0.0.1 --port 8091 --ctx-size 4096 --parallel 1 --threads 4 --n-gpu-layers 0 --reasoning off --no-ui --cors-origins http://127.0.0.1:8091 --no-cors-credentials
exit /b %ERRORLEVEL%
