# Tokenízate-meter

*Español · [English](README.en.md)*

Medidor del uso de tu suscripción de Claude en la bandeja de Windows.

- **Ícono en la bandeja** con el % usado en dígitos tipo reloj despertador que cambian de verde a naranja y a rojo.
- **Popup** (clic en el ícono) con el detalle: sesión de 5 h, semanal, en qué lo usas, uso por proyecto, por modelo y un emoticón de ánimo.
- **Widget de escritorio** semitransparente que vive detrás de tus ventanas, como parte del fondo de pantalla, o fijado al frente con la 📌 chincheta.
- **En español o inglés**, se cambia desde el menú del ícono.
- **Ritmo semanal**: te dice si vas dentro del promedio diario (100 % ÷ 7 días) o arriba de él.
- **Avisos** de Windows al 80 %, al 95 % y al llegar al límite, y uno al día si vas arriba del ritmo.

> Proyecto independiente, no afiliado ni respaldado por Anthropic. "Claude" es marca de Anthropic.

Developed by: **[Del-Angel Tecnologías Informáticas](https://www.tecnologiasinformaticas.com)**

![Ícono en la barra de tareas](docs/bandeja.png)

| Popup | Widget | Widget en modo blanco |
|---|---|---|
| ![Popup](docs/popup.png) | ![Widget](docs/widget.png) | ![Widget en modo blanco](docs/widget-blanco.png) |

Cuando se agota el límite, el ícono muestra **FL** y el popup lo indica con el emoticón 🤬 y la hora de reinicio:

![Popup con el límite agotado](docs/popup-limite.png)

*(Capturas con datos de ejemplo.)*

## Requisitos

- Windows 10 u 11 (64 bits).
- Una suscripción de Claude (Pro, Max, Team o Enterprise). El plan gratuito no expone su límite.
- Claude Code con sesión iniciada (de ahí se toma el permiso para leer tu uso):
  ```powershell
  irm https://claude.ai/install.ps1 | iex
  claude auth login
  ```
  Si después de instalarlo PowerShell no encuentra `claude`, agrega `%USERPROFILE%\.local\bin` a tu PATH o corre `& "$env:USERPROFILE\.local\bin\claude.exe" auth login`.

## Instalación

1. Descarga `Tokenizate.exe` de la sección **Releases** y guárdalo en una carpeta fija (por ejemplo `%LOCALAPPDATA%\Tokenizate`).
2. Ábrelo. Aparece un ícono con dos dígitos junto al reloj de Windows (si no lo ves, búscalo en la flechita ^ de íconos ocultos y arrástralo a la barra).
3. La primera vez se activa **Iniciar con Windows** y se crea un acceso en el menú Inicio. Puedes desactivarlo desde el menú del ícono.

No necesita instalar .NET: el `.exe` lo trae incluido.

## Uso

- **Clic izquierdo** en el ícono: abre o cierra el popup.
- **Clic derecho**: abrir detalle, actualizar, mostrar/ocultar widget, fijar widget al frente, qué medir, modo blanco, **Idioma / Language** (Español o English), iniciar con Windows y salir.

### Qué se mide

En **Medir** eliges **Sesión de 5 h** o **Semanal**. Esa elección manda en los dígitos del ícono, del widget y del popup, y siempre se indica cuál es ("5 H" o "SEMANA"). Si el otro límite pasa de 80 % aparece un aviso pequeño (por ejemplo "⚠ Semanal 81 %"). Los avisos de Windows usan siempre el más alto de los dos.

### Ritmo semanal

¿Vas bien para que la cuota semanal te alcance los 7 días? Se reparte en partes iguales: **100 % ÷ 7 ≈ 14.3 % por día**.

- La semana empieza 7 días antes de su reinicio, y **los días cortan a la hora del reinicio** (por ejemplo, a las 6:00 a. m.), no a medianoche.
- **Día N** = días completos desde el inicio + 1 (de 1 a 7). **Permitido hasta hoy** = N × 14.3 %.
- **Dentro del ritmo** (verde) si llevas eso o menos; **un poco arriba** (naranja) hasta 5 puntos más; **arriba del ritmo** (rojo) si pasas de ahí.
- También ves cuánto te queda para hoy y tu promedio diario (lo que llevas ÷ N).

Ejemplo: si la semana arrancó el sábado a las 6:00 a. m., el lunes a las 10:00 a. m. es el día 3 y tienes permitido hasta 42.9 %. Con 35 % vas **dentro**; con 43 % vas **arriba**. Ojo: el lunes a las 5:00 a. m. todavía es el día 2 (28.6 %).

En el popup aparece bajo la barra semanal y con una **rayita blanca** en la barra que marca el tope de hoy; en el widget, la misma rayita y la línea "Ritmo: dentro (35 / 42.9 %)"; en el tooltip del ícono, "Ritmo: dentro/arriba". El aviso diario se desactiva en el menú del ícono: "Avisar si voy arriba del ritmo".

### Widget

- Se mueve arrastrándolo con el mouse; recuerda su posición.
- **Chincheta** (arriba a la derecha): fija el widget **al frente**, encima de todas las ventanas. Otro clic lo regresa al fondo. También desde el menú del ícono: "Fijar widget al frente".
- **Modo blanco**: todo el texto, íconos y barras en blanco, para leerse sobre cualquier fondo.
- **Transparencia del widget** (0–90 %) en el popup: solo el fondo se vuelve transparente, el texto queda sólido.
- Se oculta o se muestra desde el menú del ícono o el botón del popup.

### Emoticón de ánimo

Arriba a la derecha del popup, según el % que estés midiendo: 😴 0–9 · 🤤 10–19 · 😪 20–29 · 🤨 30–39 · 😟 40–49 · 😣 50–59 · 😖 60–69 · 😫 70–79 · 😡 80–94 · 🤬 95–100.

### En qué lo usas

Reparto de tu uso semanal entre Claude Code, Chats, Cowork y otros, tal como lo reporta Anthropic.

### Por modelo

Qué proporción de tus tokens de **Claude Code** se fue en cada modelo (Opus, Sonnet, Haiku…) desde el inicio de tu semana de uso (reinicio semanal − 7 días), de mayor a menor, con un máximo de 4 modelos + "Otros". Solo aparece en el popup.

- Cuenta entrada + salida + escritura de caché, sin lecturas de caché, e incluye a los **subagentes**. Las cifras por proyecto solo cuentan la conversación principal, así que las dos secciones no tienen por qué sumar lo mismo.
- Si configuraste un equipo remoto, suma los dos.
- Es una proporción de tokens, **no un % de tu cuota**: Anthropic no publica cuánto pesa cada modelo en el límite.

## Uso por proyecto (opcional, otro equipo por SSH)

El popup y el widget muestran los tokens de hoy por proyecto de Claude Code (entrada + salida + escritura de caché; no cuenta las lecturas de caché, que son la relectura barata del contexto), leídos de `~/.claude/projects` de este equipo. Para sumar otro equipo (por ejemplo un Ubuntu en tu red de Tailscale):

1. Comprueba que entras sin contraseña desde PowerShell: `ssh usuario@100.x.y.z` (llave SSH o Tailscale SSH) y que allá existe `python3`.
2. En `%APPDATA%\Tokenizate\settings.json` agrega `"RemoteHost": "usuario@100.x.y.z"` (y, si quieres, `"RemoteName": "Ubuntu"`).
3. Cierra y vuelve a abrir Tokenízate-meter.

Cada 5 min ejecuta allá `python3 -` con [scripts/tokenizate-summary.py](scripts/tokenizate-summary.py) por stdin: no instala nada y solo lee los contadores de uso, nunca el texto de las conversaciones. Si el equipo no responde, verás "⚠ Ubuntu sin conexión" y lo demás sigue funcionando.

El total de tu cuenta (los porcentajes) ya incluye todo lo que usas en cualquier equipo, en el celular y en claude.ai; el detalle por proyecto solo existe para Claude Code.

## Ajustes

Se guardan en `%APPDATA%\Tokenizate\settings.json`:

| Clave | Qué hace |
|---|---|
| `Metric` | `"session"` o `"weekly"`: qué límite se mide. |
| `WidgetVisible`, `WidgetX`, `WidgetY` | Visibilidad y posición del widget. |
| `WidgetWhite` | Modo blanco del widget. |
| `WidgetPinned` | Widget fijado al frente. |
| `PaceAlert` | Aviso diario si vas arriba del ritmo semanal (por defecto, sí). |
| `Language` | `"es"` o `"en"` (vacío = el idioma de Windows). |
| `WidgetTransparency` | Transparencia del fondo del widget, 0–90. |
| `RemoteHost`, `RemoteName` | Equipo remoto para el uso por proyecto (vacío = desactivado). |

La última lectura de uso se guarda en `%APPDATA%\Tokenizate\last-usage.json` (no contiene secretos) para mostrar algo al arrancar.

## Privacidad

- Lee el token de `%USERPROFILE%\.claude\.credentials.json` (o `CLAUDE_CONFIG_DIR`) y lo envía **solo** a `api.anthropic.com` (y a `platform.claude.com` para renovarlo cuando vence, igual que Claude Code).
- Nunca registra ni muestra tokens.
- No envía tus datos a ningún otro lugar. El uso por proyecto solo lee contadores de tokens.

## Aviso

La consulta de uso (`/api/oauth/usage`) no está documentada oficialmente por Anthropic y podría cambiar o dejar de funcionar sin aviso. También tiene límite de frecuencia: la app consulta cada 2 min y, si Anthropic pide esperar (error 429), espacia los reintentos hasta 30 min conservando la última lectura.

## Compilar desde el código

```powershell
cd src\Tokenizate
dotnet publish -c Release -o ..\..\publish
# El .exe queda en publish\Tokenizate.exe
```

Para regenerar las capturas de este README sin consultar la API:

```powershell
Tokenizate.exe --preview docs --demo
```

Pruebas del ritmo semanal y del uso por modelo: `Tokenizate.exe --selftest` (código de salida 0 = todo bien).

Si la lectura se ve vieja, `%APPDATA%\Tokenizate\status.log` dice qué respondió Anthropic en cada consulta (ok, 429 o el error; nunca tokens).

Los textos están en [src/Tokenizate/Strings.cs](src/Tokenizate/Strings.cs): para agregar un idioma basta otro diccionario.

## Créditos

- Emoji: [Microsoft Fluent Emoji](https://github.com/microsoft/fluentui-emoji) (MIT). Ver [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

## Licencia

MIT
