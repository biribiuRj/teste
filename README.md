# FrankMega - Private File Sharing (Home Server)

Serviço privado de compartilhamento de arquivos temporários com autenticação e controle de download.

## Stack
- ASP.NET Core 8 (Minimal APIs)
- ASP.NET Identity + EF Core
- SQLite por padrão (PostgreSQL opcional por env var)
- UI server-side simples com tema inspirado no Mega (variáveis HSL + dark mode)
- Docker + Cloudflare Tunnel

## Recursos implementados
- Setup inicial de admin (`/setup`) condicionado por `APP__ALLOW_INITIAL_SETUP` e ausência de usuários.
- Sem cadastro público: criação de usuários apenas por convite (`/invite/accept?code=...`).
- Login com lockout e rate limiting interno.
- Upload de arquivo único com:
  - limite máximo de tamanho por env (`App:MaxUploadMb`)
  - limite de downloads (default 5)
  - expiração máxima de 24h
  - hash SHA-256 exibido após upload
- Link público de download (`/download/{hash}`) com contador transacional de downloads e expiração.
- Worker de limpeza automática para remover arquivos expirados/estourados.
- API key por usuário para upload programático (`POST /api/upload` com header `X-API-Key`).
- Administração de convites (`/admin/invites`).
- Headers de segurança básicos + HSTS opcional (`APP__STRICT_SECURITY=true`).

## Limitações atuais
- O esqueleto de 2FA TOTP/passkeys está previsto no modelo/Identity, mas ainda não há fluxo UI completo para passkeys.
- SMTP e reset por email ainda não estão conectados (somente documentação de variáveis recomendadas).
- UI não compila Tailwind em pipeline; usa CSS com tokens HSL e `tailwind.config.js` como referência de tema.

## Variáveis de ambiente
- `ASPNETCORE_ENVIRONMENT`
- `APP__BASE_URL`
- `APP__STRICT_SECURITY=true|false`
- `APP__ALLOW_INITIAL_SETUP=true|false`
- `APP__FILES_DIRECTORY=/var/lib/frankmega/files`
- `APP__MAX_UPLOAD_MB=100`
- `APP__DEFAULT_DOWNLOAD_LIMIT=5`
- `APP__MAX_EXPIRY_HOURS=24`
- `APP__USE_POSTGRES=true|false`
- `APP__DB_CONNECTION=<connection string>`
- SMTP (planejado): `SMTP_HOST`, `SMTP_PORT`, `SMTP_USER`, `SMTP_PASSWORD`, `SMTP_FROM`

## Rodando local
```bash
dotnet restore ConsoleApp1/ConsoleApp1.csproj
dotnet run --project ConsoleApp1/ConsoleApp1.csproj
```

## Rodando com Docker + Tunnel
```bash
docker compose up -d --build
```

1. Crie o túnel no Zero Trust e configure `CLOUDFLARE_TUNNEL_TOKEN`.
2. Aponte `frankmega.example.com` para o túnel.
3. Garanta que o service `frankmega` esteja acessível em `http://frankmega:8080` para o `cloudflared`.
4. Aplique regras de rate limiting no Cloudflare (ver `cloudflare-rules.md`).

## Segurança
- TTL máximo de arquivo: 24h.
- Limite de downloads por link.
- Rate limiting em `/login`, `/download/{hash}`, hashes inválidos e 404 suspeitos.
- Registro privado por convites.
- Recomendações:
  - Rodar atrás de Cloudflare com TLS fim-a-fim.
  - Montar volume persistente em `/var/lib/frankmega/files`.
  - Habilitar backups e retenção curta de logs.
