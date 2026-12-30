# Cambios

## 2.0.0 — 2026-12-30

- **Nueva interfaz en Avalonia, para Windows y Linux.** El detalle ahora vive en un solo widget, con modo básico y completo. macOS compila, pero queda sin probar y sin descarga.
- **Tamaño libre** y **orden de las áreas** a tu gusto; el ojo oculta secciones completas o datos sueltos.
- **Apariencia propia**: imagen de fondo, colores, imágenes por % y temas para exportar e importar.
- Avisos también al 100 %, con casillas para apagarlos y un botón de prueba.
- Iniciar con el sistema, ahora apagado por defecto.
- Ícono propio para el ejecutable.
- Paquete para Linux con instalador y desinstalador, sin `sudo`.
- Guarda sus ajustes aparte (`settings-v2.json`) y la primera vez toma idioma, qué medir y equipo remoto de la 1.x.

## 1.3.0 — 2026-12-29

- **Uso por modelo** en el popup: sección "Por modelo · esta semana (Claude Code)" con la proporción y los tokens de cada modelo (Opus, Sonnet, Haiku…) desde el inicio de tu semana de uso, sumando este equipo y el remoto. Máximo 4 modelos + "Otros".
- Incluye los tokens de los subagentes, que suelen usar otro modelo. Las cifras por proyecto no cambian.
- `--selftest` prueba también los nombres y la agrupación por modelo.

## 1.2.0 — 2026-12-28

- **Ritmo semanal**: compara tu uso semanal con el promedio diario (100 % ÷ 7 por día, con los días cortando a la hora del reinicio). Sección en el popup, rayita del tope de hoy en la barra semanal (popup y widget), línea en el widget y estado en el tooltip.
- Aviso de Windows una vez al día si vas arriba del ritmo (menú: "Avisar si voy arriba del ritmo").
- `--selftest` con pruebas de la fórmula.
- `status.log` con el resultado de cada consulta, para diagnosticar lecturas viejas; espera máxima ante 429 de 30 min.

## 1.1.0 — 2026-12-12

- Interfaz en **español e inglés**: menú del ícono → "Idioma / Language". Por defecto, el idioma de Windows.
- **Chincheta** en el widget para fijarlo al frente (o regresarlo al fondo); también en el menú del ícono.
- "Developed by: Del-Angel Tecnologías Informáticas" con enlace a www.tecnologiasinformaticas.com en el widget, el popup y el README.
- README en inglés (README.en.md) y captura en inglés.

## 1.0.0 — 2026-12-05

- "Iniciar con Windows" (activado la primera vez) y acceso directo en el menú Inicio.
- Uso por proyecto sin contar lecturas de caché.
- Publicación como un solo `.exe` autocontenido (win-x64).
- README con capturas e instrucciones; `--preview <carpeta> --demo` para regenerarlas.

## 0.6.0

- Sección "Por proyecto · hoy" en popup y widget: este equipo y, opcionalmente, otro por SSH (Tailscale).

## 0.5.x

- Emoticón de ánimo en el popup según el % usado, con emojis Microsoft Fluent (MIT).

## 0.4.x

- Selector "Medir: Sesión de 5 h | Semanal", modo blanco y transparencia por píxel del widget.
- Manejo del límite de frecuencia (429) y última lectura guardada.
- Iconografía de línea en popup y widget.

## 0.3.0

- Widget de escritorio.

## 0.2.0

- Renovación automática de la sesión de Claude Code y desglose "En qué lo usas".

## 0.1.0

- Ícono en la bandeja con dígitos tipo reloj y popup de detalle.
