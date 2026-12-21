"""Controle de acesso do Atômica Print Lab. Nenhum segredo vai para o navegador."""
from datetime import date, datetime, timedelta
from zoneinfo import ZoneInfo
import re
import time

import psycopg
import streamlit as st
import branding as brand

FUSO = ZoneInfo("America/Sao_Paulo")
GOOGLE = "https://accounts.google.com"
META = GOOGLE + "/.well-known/openid-configuration"


def email_valido(valor):
    email = str(valor).strip().lower()
    if len(email) > 254 or not re.fullmatch(r"[^@\s]+@[^@\s]+\.[^@\s]+", email):
        raise ValueError("E-mail inválido")
    return email


def identidade(user):
    if (user.get("iss") not in (GOOGLE, "accounts.google.com")
            or user.get("email_verified") is not True or not user.get("sub")
            or not isinstance(user.get("exp"), (float, int)) or user["exp"] <= time.time()):
        return None
    try:
        return email_valido(user.get("email"))
    except ValueError:
        return None


def admin():
    return email_valido(st.secrets["acesso"]["admin_email"])


def banco():
    return psycopg.connect(st.secrets["acesso"]["database_url"], connect_timeout=6,
                           prepare_threshold=None)


def exigir_admin():
    if not st.user.is_logged_in or identidade(st.user) != admin():
        raise PermissionError("Sessão administrativa inválida")


def listar():
    exigir_admin()
    with banco() as db:
        db.execute("""CREATE TABLE IF NOT EXISTS atomica_acessos (
            email TEXT PRIMARY KEY, validade DATE NOT NULL,
            suspenso BOOLEAN NOT NULL DEFAULT FALSE,
            alterado TIMESTAMPTZ NOT NULL DEFAULT now())""")
        return db.execute("SELECT email, validade, suspenso FROM atomica_acessos ORDER BY email").fetchall()


def salvar(email, validade, suspenso):
    exigir_admin()
    email = email_valido(email)
    if email == admin() or type(validade) is not date or type(suspenso) is not bool:
        raise ValueError("Dados de acesso inválidos")
    with banco() as db:
        db.execute("""INSERT INTO atomica_acessos(email, validade, suspenso)
                      VALUES (%s, %s, %s) ON CONFLICT (email) DO UPDATE SET
                      validade=excluded.validade, suspenso=excluded.suspenso, alterado=now()""",
                   (email, validade, suspenso))


def hoje():
    return datetime.now(FUSO).date()


def situacao(validade, suspenso):
    if suspenso:
        return "Suspenso"
    return "Ativo" if validade >= hoje() else "Vencido"


def consultar(email):
    if email == admin():
        return "Administrador", None
    with banco() as db:
        row = db.execute("SELECT validade, suspenso FROM atomica_acessos WHERE email=%s",
                         (email,)).fetchone()
    return (situacao(*row), row[0]) if row else ("Sem cadastro", None)


def sair():
    st.session_state.clear()
    st.logout()
    st.stop()


def capa():
    st.html("""
    <style>
    [data-testid="stHeader"]{background:transparent;color:#fafafa}
    .stApp{background:radial-gradient(ellipse at 12% 8%,#112933 0,transparent 48%),
        radial-gradient(ellipse at 94% 95%,#301223,transparent 46%),#0c0c0e;color:#fafafa}
    .stMainBlockContainer{max-width:530px;padding:clamp(4rem,12vh,10rem) 1rem 2rem}
    .st-key-portal{background:#16161b;border:1px solid #32323a;border-radius:24px;
        padding:clamp(22px,5vw,42px);box-shadow:0 24px 80px #0005;overflow:hidden}
    .lab{text-align:center;font-family:system-ui,sans-serif}
    .lab img{width:min(210px,76%);max-height:115px;object-fit:contain;filter:drop-shadow(0 0 1px #fff7)}
    .lab .cores{height:4px;width:78px;margin:22px auto;border-radius:8px;
      background:linear-gradient(90deg,#1ba9d8 33%,#ee1d7e 33% 66%,#f5dd1e 66%)}
    .lab h1{letter-spacing:-1px;color:white;font-size:1.85rem;padding:0 0 10px}
    .lab p{font-size:.96rem;color:#c3c3d0;line-height:1.55;margin:0 0 14px}
    .st-key-portal button{background:white;color:#141419;border:0;border-radius:12px;
      min-height:51px;font-weight:650}
    .st-key-portal button:hover{background:#ccf2ff;color:#101017}
    .st-key-portal button p{color:inherit;font-weight:650}
    .nota{text-align:center;color:#b7b7c5;font-size:.84rem}
    </style>""")
    with st.container(key="portal"):
        st.html(f"""<div class="lab"><img alt="Atômica Print" src="{brand._sidebar_logo_data_uri()}">
            <div class="cores"></div><h1>Atômica Print Lab</h1>
            <p>Entre com a conta Google autorizada para acessar o estúdio de criação e impressão.</p></div>""")
        if st.button("Entrar com Google", width="stretch", icon=":material/login:"):
            st.login()
        st.html('<div class="nota">Precisa de acesso? Solicite a liberação à Atômica Print.</div>')
    st.stop()


def painel():
    rows = listar()
    st.title("Controle de acessos")
    st.caption("A validade inclui o dia escolhido até 23h59, no horário de Brasília.")
    dados = {e: (v, b) for e, v, b in rows}
    for col, status in zip(st.columns(3), ("Ativo", "Vencido", "Suspenso")):
        col.metric(status + "s", sum(situacao(v, b) == status for v, b in dados.values()))
    opcao = st.selectbox("Adicionar ou editar", ["Novo usuário", *dados])
    novo = opcao not in dados
    validade, bloqueio = dados.get(opcao, (hoje() + timedelta(days=29), False))
    with st.form("editar_" + opcao):
        email = st.text_input("E-mail da conta Google", "" if novo else opcao, disabled=not novo)
        fim = st.date_input("Último dia de acesso", validade, format="DD/MM/YYYY",
                            min_value=date(2000, 1, 1), max_value=date(2100, 12, 31))
        suspenso = st.checkbox("Suspender acesso", bloqueio)
        if st.form_submit_button("Salvar acesso", type="primary"):
            try:
                alvo = email_valido(email) if novo else opcao
                if novo and alvo in dados:
                    st.warning("Escolha o e-mail na lista para editar o cadastro existente.")
                elif alvo == admin():
                    st.warning("A conta administradora tem acesso permanente.")
                elif not fim or (novo and fim < hoje()):
                    st.warning("Selecione uma data válida.")
                else:
                    salvar(alvo, fim, suspenso)
                    st.session_state["_aviso_acesso"] = alvo
                    st.rerun()
            except ValueError:
                st.warning("Confira o e-mail e a data de validade.")
    if alvo_salvo := st.session_state.pop("_aviso_acesso", None):
        st.success("Cadastro salvo.")
        st.text(alvo_salvo)
    if rows:
        st.dataframe([{"E-mail": e, "Válido até": v.strftime("%d/%m/%Y"),
                       "Situação": situacao(v, b)} for e, v, b in rows], hide_index=True)
    else:
        st.info("Nenhum usuário cadastrado. A conta administradora já tem acesso.")
    st.stop()


@st.fragment(run_every="60s")
def vigiar(email):
    try:
        if (identidade(st.user) != email or
                consultar(email)[0] not in ("Administrador", "Ativo")):
            st.rerun()
    except (psycopg.Error, KeyError, ValueError):
        st.rerun()


def entrar():
    st.set_page_config(page_title=brand.APP_TITLE, page_icon=brand.icon_image(), layout="wide")
    try:
        auth = st.secrets["auth"]
        if (auth["server_metadata_url"] != META or
                not all(auth[k] for k in ("cookie_secret", "client_id", "client_secret", "redirect_uri"))
                or not admin() or not st.secrets["acesso"]["database_url"]):
            raise ValueError()
    except (FileNotFoundError, KeyError, ValueError):
        st.error("Atômica Print Lab em configuração. Acesso temporariamente indisponível.")
        st.stop()
    if not st.user.is_logged_in:
        capa()
    email = identidade(st.user)
    if not email:
        st.warning("Sessão expirada ou e-mail não verificado. Entre novamente.")
        if st.button("Encerrar sessão"):
            sair()
        st.stop()
    try:
        estado, fim = consultar(email)
        if estado not in ("Administrador", "Ativo"):
            st.title("Acesso indisponível")
            st.text(email)
            st.warning({"Vencido": "Seu prazo terminou. Solicite a renovação.",
                        "Suspenso": "Seu acesso está suspenso. Contate a Atômica Print.",
                        "Sem cadastro": "Solicite o cadastro desta conta à Atômica Print."}[estado])
            if st.button("Verificar novamente"):
                st.rerun()
            if st.button("Sair"):
                sair()
            st.stop()
        vigiar(email)
        with st.sidebar:
            st.text(email)
            st.caption("Administrador" if not fim else f"Acesso até {fim:%d/%m/%Y}")
            gerenciar = estado == "Administrador" and st.toggle("Gerenciar usuários")
            if st.button("Sair da conta", icon=":material/logout:"):
                sair()
        if gerenciar:
            painel()
    except (psycopg.Error, PermissionError):
        st.error("Não foi possível consultar as permissões. Tente novamente em instantes.")
        if st.button("Tentar novamente"):
            st.rerun()
        st.stop()
