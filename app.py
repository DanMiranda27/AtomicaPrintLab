"""Ponto de entrada do Streamlit e do pacote Windows."""
from pathlib import Path
import sys


def main():
    # O executável instalado usa a mesma estrutura da recuperação de rascunhos.
    desktop = (sys.platform == "win32" and
               (Path(sys.executable).parent.parent / "AtomicaPrintLab.exe").is_file())
    if not desktop:
        from acesso import entrar
        entrar()
    from atomica_editor import main as editor
    editor()


if __name__ == "__main__":
    main()
