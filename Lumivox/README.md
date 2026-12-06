# Lumivox

Prototipo de UI de escritorio para una app de chat comunitario, hecho en **C# + WPF (.NET 8)**.

## Qué trae
- **Rail de servidores** con indicador "pill" animado, rebote al hover y botón "+" que gira.
- **Barra lateral** con navegación seleccionable (barra de acento, tinte, desplazamiento al hover).
- **Chat real en la UI**: mensajes con entrada animada, indicador de "escribiendo…" y respuestas simuladas.
- **Circle** (amigos), **Knocks** (solicitudes con aceptar/ignorar animado), **Plugboard** (apps con switches),
  **Happenings** (eventos), **Explore**, **Settings** y **crear servidor**.
- **Canal de voz** con ecualizador animado, anillo de "hablando" y controles que cambian de estado.
- **Miembros** online/offline con panel que se desliza al ocultarse.
- **Toasts** animados, transiciones entre vistas, intro de la ventana, tema oscuro violeta/turquesa.

## Ejecutar
Requisitos: Windows 10/11 y .NET 8 SDK.

```powershell
dotnet run
```

o abre `Lumivox.csproj` en Visual Studio 2022.

## Estructura
- `App.xaml` — paleta y estilos animados (botones, rail, nav, TextBox, switch, scrollbar).
- `MainWindow.xaml` — layout general.
- `MainWindow.xaml.cs` — datos, helpers de animación, navegación, chat.
- `Views.cs` — cada pantalla (Circle, Knocks, voz, Plugboard, etc.).

## Nota
Sigue siendo un prototipo de UI: no hay red, cuentas ni persistencia.
