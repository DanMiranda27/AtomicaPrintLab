# Atômica Print Lab • Acesso ao editor

## Preparar o serviço

Mantenha o aplicativo privado até concluir os testes. Confira se o arquivo de entrada da implantação é `app.py`. Executar `atomica_editor.py` diretamente pula a proteção. O pacote Windows é independente.

1. No [Google Cloud](https://console.cloud.google.com/auth/clients), configure o Google Auth Platform para o Atômica Print Lab. Use público externo se houver clientes fora da sua organização. Em modo de teste, adicione as contas de teste, inclusive a administradora. Crie um cliente OAuth do tipo aplicativo da Web. Cadastre a URI exata `https://atomicaprintlab.streamlit.app/oauth2callback`. Use o endereço real da implantação se mudar o domínio.
2. Prepare um PostgreSQL persistente em um banco dedicado. Use uma conta com permissão de conexão e criação de tabela em um esquema privado, sem exposição por API pública. Use conexão TLS com validação do certificado do provedor. A primeira abertura de **Gerenciar usuários** cria a tabela `atomica_acessos`.
3. Em [Streamlit Community Cloud](https://share.streamlit.io/), abra as configurações do app e edite **Secrets**, mantendo as configurações existentes. Substitua os valores de exemplo abaixo. Use o e-mail Google completo do administrador, em minúsculas. Gere uma chave aleatória longa e exclusiva para o cookie, por exemplo com um gerenciador de senhas. Guarde as credenciais somente nos Secrets. Nunca envie o arquivo de segredos ao repositório.

```toml
[auth]
redirect_uri = "https://atomicaprintlab.streamlit.app/oauth2callback"
cookie_secret = "SUBSTITUIR"
client_id = "SUBSTITUIR"
client_secret = "SUBSTITUIR"
server_metadata_url = "https://accounts.google.com/.well-known/openid-configuration"

[acesso]
admin_email = "SUBSTITUIR"
database_url = "postgresql://USUARIO:SENHA@HOST:5432/BANCO?sslmode=verify-full&sslrootcert=system"
```

Para o banco, use o endereço fornecido pelo provedor e codifique caracteres especiais da senha na URL. Se necessário, configure a autoridade certificadora indicada pelo provedor.

## Publicação e uso

- Aplique as alterações no ramo de implantação. Verifique a tela de login e entre com a conta administrativa. Na barra lateral, ative **Gerenciar usuários**. Cadastre o e-mail Google e o último dia permitido. Desative a opção para voltar ao editor.
- Para renovar, selecione a pessoa, altere a data, desmarque a suspensão se necessário e salve. O prazo termina à meia-noite seguinte, em Brasília. Contas suspensas permanecem bloqueadas mesmo se tiverem prazo válido.
- Antes de tornar o app público, teste com outra conta autorizada a abrir a implantação privada. Confira a recusa sem cadastro, a liberação com cadastro e o bloqueio após suspensão. Confirme que o painel administrativo só aparece para a conta administradora. Guarde os projetos antes de sair ou quando a sessão estiver próxima de expirar.
- Depois dos testes, altere a visibilidade no Streamlit para pública. Confirme em janela anônima que aparece apenas o portal. Execute a verificação de disponibilidade pelo GitHub Actions. Ela não usa credenciais. O agendamento a cada quatro horas depende do GitHub e do Streamlit e não garante disponibilidade contínua.
- Se houver falha, retorne a implantação ao modo privado antes de reverter qualquer proteção. O repositório público não protege o código-fonte contra cópias.

[Autenticação no Streamlit](https://docs.streamlit.io/develop/concepts/connections/authentication) · [Compartilhamento](https://docs.streamlit.io/deploy/streamlit-community-cloud/share-your-app)
