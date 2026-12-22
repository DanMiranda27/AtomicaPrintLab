"""Ponto de entrada do Atômica Print Lab para Streamlit e Windows."""
from importlib import reload

import atomica_editor


def main():
    # Uma sessão ativa pode ainda ter o editor anterior à unificação do Upload.
    if not getattr(atomica_editor, "UNIFIED_UPLOAD", False):
        reload(atomica_editor)
    atomica_editor.main()


if __name__ == "__main__":
    main()
