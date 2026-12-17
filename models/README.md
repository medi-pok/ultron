# Local model files

Place user-provided GGUF model files in this directory when local model loading is implemented and configured. Model weights are intentionally excluded from Git because of their size and licensing. ULTRON does not download models automatically. The current llama.cpp adapter connects to a separately started loopback server; this folder is not yet a model manager.
