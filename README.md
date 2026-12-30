# Tokenízate-meter

*Español · [English](README.en.md)*

Medidor del uso de tu suscripción de Claude, siempre a la vista en tu escritorio.

- **Widget** con tu sesión de 5 h, tu límite semanal y cuándo se reinicia cada uno. En **modo básico** o **completo**, que además muestra en qué lo usas, por modelo y por proyecto.
- **Ícono en la bandeja** con el % usado en dígitos tipo reloj despertador que cambian de verde a naranja y a rojo.
- **Ritmo semanal**: te dice si vas dentro del promedio diario (100 % ÷ 7 días) o arriba de él.
- **A tu gusto**: tamaño libre, orden de las áreas, ocultar lo que no quieras ver, imagen de fondo, colores e imágenes propias según el %.
- **Avisos** al 80, 95 y 100 %, y uno al día si vas arriba del ritmo.
- **En español o inglés.**

> Proyecto independiente, no afiliado ni respaldado por Anthropic. "Claude" es marca de Anthropic.

Developed by: **[Del-Angel Tecnologías Informáticas](https://www.tecnologiasinformaticas.com)**

| Completo | Personalizado | Básico |
|---|---|---|
| ![Modo completo](docs/v2/completo-oscuro.png) | ![Con imagen de fondo y colores propios](docs/v2/completo-personal.png) | ![Modo básico](docs/v2/basico-oscuro.png) |

*(Capturas con datos de ejemplo.)*

## Sistemas

| Sistema | Estado |
|---|---|
| Windows 10 u 11 (64 bits) | Probado en Windows 11 |
| Linux de 64 bits (Intel o AMD) | Probado en Ubuntu 26.04 con GNOME |
| macOS 14 o más nuevo | **Sin probar**: el código compila, pero no hay descarga para Mac |

¿Prefieres la versión anterior, solo para Windows? Está en la [1.3.0](https://github.com/tuasesor/tokenizate-meter/tree/v1.3.0).

## Requisitos

- Una suscripción de Claude (Pro, Max, Team o Enterprise). El plan gratuito no expone su límite.
- [Claude Code](https://claude.com/claude-code) con sesión iniciada en ese equipo (`claude auth login`). De ahí se toma el permiso para leer tu uso.

No necesitas instalar .NET: el programa lo trae incluido.

## Instalación

### Windows

1. Descarga `Tokenizate2.exe` de la sección **[Releases](https://github.com/tuasesor/tokenizate-meter/releases)** y guárdalo en una carpeta fija (por ejemplo `%LOCALAPPDATA%\Tokenizate`).
2. Ábrelo. Aparecen el widget y un ícono junto al reloj (si no lo ves, búscalo en la flechita ^ de íconos ocultos y arrástralo a la barra).

El programa no está firmado digitalmente, así que Windows puede avisar "Windows protegió su PC": elige **Más información → Ejecutar de todas formas**.

### Linux

```sh
tar -xzf tokenizate-meter-2.0.0-linux-x64.tar.gz
cd tokenizate-meter-2.0.0-linux-x64
./instalar.sh
```

Se instala solo para tu usuario, sin `sudo`. El `LEEME.md` del paquete explica cómo desinstalarlo.

## Uso

- **Clic en el ícono**: muestra u oculta el widget. **Clic derecho** en el ícono: menú con qué medir, modo, idioma, fijar al frente, Apariencia, Ajustes y salir.
- **Mover y estirar**: arrastra el widget de donde quieras y estíralo desde cualquier borde o esquina. Recuerda el tamaño de cada modo.
- **Botones del encabezado**: cambiar de modo, Ajustes, actualizar y fijar al frente.
- **Ocultar**: pasa el mouse por una sección y pulsa el ojo, o haz clic derecho sobre un dato. Todo se recupera en Ajustes → Secciones, donde también cambias el orden.
- **Iniciar con el sistema**: apagado por defecto; se enciende en Ajustes → General.

### Apariencia

- Temas oscuro, claro y alto contraste, y transparencia del fondo.
- **Imagen de fondo** PNG o JPG, con un velo ajustable para que se lea el texto.
- **Colores** de acento, fondo, texto y escala de %.
- **Imágenes por %**: tus propias imágenes en lugar del emoticón, en los tramos que quieras.
- **Temas para compartir** en un archivo `.tokentheme`. Solo lleva apariencia, nunca datos de tus equipos o proyectos.

### Ritmo semanal

¿Vas bien para que la cuota semanal te alcance los 7 días? Se reparte en partes iguales: **100 % ÷ 7 ≈ 14.3 % por día**.

- La semana empieza 7 días antes de su reinicio, y **los días cortan a la hora del reinicio** (por ejemplo, a las 6:00 a. m.), no a medianoche.
- **Día N** = días completos desde el inicio + 1 (de 1 a 7). **Permitido hasta hoy** = N × 14.3 %.
- **Dentro del ritmo** (verde) si llevas eso o menos; **un poco arriba** (naranja) hasta 5 puntos más; **arriba del ritmo** (rojo) si pasas de ahí.

Ejemplo: si la semana arrancó el sábado a las 6:00 a. m., el lunes a las 10:00 a. m. es el día 3 y tienes permitido hasta 42.9 %. Con 35 % vas **dentro**; con 43 % vas **arriba**. La rayita blanca de la barra semanal marca el tope de hoy.

### Por modelo

Qué proporción de tus tokens de **Claude Code** se fue en cada modelo desde el inicio de tu semana de uso.

- Cuenta entrada + salida + escritura de caché, sin lecturas de caché, e incluye a los **subagentes**. Las cifras por proyecto solo cuentan la conversación principal, así que las dos secciones no tienen por qué sumar lo mismo.
- Es una proporción de tokens, **no un % de tu cuota**: Anthropic no publica cuánto pesa cada modelo en el límite.

### Por proyecto

Tokens de hoy por proyecto de Claude Code, leídos de `~/.claude/projects` de este equipo. Para sumar otro equipo por SSH (opcional):

1. Comprueba que entras sin contraseña: `ssh usuario@100.x.y.z` (llave SSH o Tailscale SSH) y que allá existe `python3`.
2. Cierra Tokenízate-meter y en `settings-v2.json` agrega `"RemoteHost": "usuario@100.x.y.z"` (y, si quieres, `"RemoteName": "Ubuntu"`).
3. Vuelve a abrirlo.

Cada 5 min ejecuta allá `python3 -` con [scripts/tokenizate-summary.py](scripts/tokenizate-summary.py) por stdin: no instala nada y solo lee los contadores de uso, nunca el texto de las conversaciones.

Los porcentajes de tu cuenta ya incluyen todo lo que usas en cualquier equipo, en el celular y en claude.ai; el detalle por modelo y por proyecto solo existe para Claude Code.

## Dónde guarda sus datos

En `%APPDATA%\Tokenizate` (Windows) o `~/.config/Tokenizate` (Linux): ajustes (`settings-v2.json`), tus imágenes, la última lectura y `status.log`, que dice qué respondió Anthropic en cada consulta. Nunca guarda tokens de acceso ahí.

## Privacidad

- Lee la sesión de `~/.claude/.credentials.json` (o `CLAUDE_CONFIG_DIR`) y la envía **solo** a `api.anthropic.com` (y a `platform.claude.com` para renovarla cuando vence, igual que Claude Code).
- Nunca registra ni muestra tokens de acceso.
- No envía tus datos a ningún otro lugar.

## Aviso

La consulta de uso (`/api/oauth/usage`) no está documentada oficialmente por Anthropic y podría cambiar o dejar de funcionar sin aviso. También tiene límite de frecuencia: la app consulta cada 2 min y, si Anthropic pide esperar (error 429), espacia los reintentos y conserva la última lectura.

## Compilar desde el código

Con el SDK de .NET 10:

```powershell
dotnet publish src\Tokenizate.Avalonia -c Release -r win-x64 -o publish\v2
```

Para Linux, `sh scripts/empaquetar-linux.sh` arma el `.tar.gz` en `publish/linux`. Más detalles en [docs/v2](docs/v2/README.md). Los textos están en [src/Tokenizate.Core/Strings.cs](src/Tokenizate.Core/Strings.cs): para agregar un idioma basta otro diccionario.

## Créditos

- Interfaz: [Avalonia](https://avaloniaui.net) (MIT). Emoji: [Microsoft Fluent Emoji](https://github.com/microsoft/fluentui-emoji) (MIT). Ver [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

## Licencia

MIT
