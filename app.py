"""Ponto de entrada do Atômica Print Lab para Streamlit e Windows."""
from importlib import reload
from pathlib import Path

import atomica_editor


def main():
    # O módulo pode continuar em memória entre atualizações do Streamlit.
    source = Path(atomica_editor.__file__)
    if source.is_file() and getattr(atomica_editor, "_EDITOR_MTIME_NS", None) != source.stat().st_mtime_ns:
        reload(atomica_editor)
    atomica_editor.main()


if __name__ == "__main__":
    main()
