# Tokenízate-meter

Medidor del uso de tu suscripción de Claude en la bandeja de Windows. Muestra el % usado con dígitos tipo reloj despertador que cambian de verde a naranja y a rojo, un popup con el detalle (sesión de 5 h, semanal, límites por modelo) y avisos al 80 % y 95 %.

> Proyecto independiente, no afiliado ni respaldado por Anthropic. "Claude" es marca de Anthropic.

Develop by: **Del-Angel Tecnologías Informáticas**

## Requisitos

- Windows 10 u 11 (64 bits).
- Una suscripción de Claude (Pro, Max, Team o Enterprise). El plan gratuito no expone su límite.
- Claude Code con sesión iniciada (de ahí se toma el permiso para leer tu uso):
  ```powershell
  irm https://claude.ai/install.ps1 | iex
  claude auth login
  ```

## Instalación

1. Descarga `Tokenizate.exe` de la sección **Releases**.
2. Ábrelo. Aparece un ícono con dos dígitos junto al reloj de Windows.
3. Clic izquierdo: abre el detalle. Clic derecho: actualizar o salir.

## Uso por proyecto (opcional, otro equipo por SSH)

El popup y el widget muestran los tokens de hoy por proyecto de Claude Code (entrada + salida + caché), leídos de `~/.claude/projects` de este equipo. Para sumar otro equipo (por ejemplo un Ubuntu en tu red de Tailscale):

1. Comprueba que entras sin contraseña: `ssh usuario@100.x.y.z` (llave SSH o Tailscale SSH) y que tiene `python3`.
2. En `%APPDATA%\Tokenizate\settings.json` pon `"RemoteHost": "usuario@100.x.y.z"` (y opcional `"RemoteName": "Ubuntu"`).
3. Reinicia Tokenízate-meter.

Cada 5 min ejecuta allá `python3 -` con [scripts/tokenizate-summary.py](scripts/tokenizate-summary.py) por stdin: no instala nada y solo lee los contadores de uso, nunca el texto de las conversaciones.

## Privacidad

- Lee el token de `%USERPROFILE%\.claude\.credentials.json` (o `CLAUDE_CONFIG_DIR`) y lo envía **solo** a `api.anthropic.com`.
- No guarda, registra ni envía tus datos a ningún otro lugar.

## Aviso

La consulta de uso (`/api/oauth/usage`) no está documentada oficialmente por Anthropic y podría cambiar o dejar de funcionar sin aviso.

## Compilar desde el código

```powershell
cd src\Tokenizate
dotnet publish -c Release
# El .exe queda en bin\Release\net10.0-windows\win-x64\publish\Tokenizate.exe
```

## Créditos

- Emoji: [Microsoft Fluent Emoji](https://github.com/microsoft/fluentui-emoji) (MIT). Ver [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

## Licencia

MIT
