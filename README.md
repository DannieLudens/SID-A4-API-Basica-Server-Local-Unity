# SID - Actividad 4: API Básica con Servidor Local en Unity

**Estudiante:** Daniel Esteban Ardila Alzate  
**Asignatura:** Sistemas Interactivos Distribuidos  

---

## Descripción

Este proyecto implementa un servidor HTTP básico en C# usando `HttpListener`, que emula el comportamiento de una REST API con autenticación por token. La aplicación de Unity desarrollada en la actividad anterior se conecta a este servidor local en vez de la API externa.

Adicionalmente incluye un juego de culebrita integrado que guarda el puntaje del jugador automáticamente al servidor.

---

## Estructura del proyecto

```
├── Assets/                  # Proyecto Unity
│   └── Scripts/
│       ├── APIManager.cs    # Manejo de peticiones HTTP
│       ├── UIManager.cs     # Control de interfaz gráfica
│       └── SnakeGame.cs     # Juego de culebrita
├── Servidor/                # API en C#
│   ├── Program.cs           # Servidor HTTP con todos los endpoints
│   └── MiAPI.csproj         # Configuración del proyecto
├── docs/                    # Build WebGL para GitHub Pages
└── README.md
```

---

## Endpoints implementados

| Método | Ruta | Descripción | Autenticación |
|--------|------|-------------|---------------|
| POST | `/api/usuarios` | Registro de usuario | No |
| POST | `/api/auth/login` | Login y obtención de token | No |
| PATCH | `/api/usuarios` | Actualizar datos (score) | x-token |
| GET | `/api/usuarios` | Listar todos los usuarios | x-token |
| GET | `/api/usuarios/:username` | Obtener perfil | x-token |

---

## ¿Cómo ejecutar el servidor local?

### Requisitos
- [.NET SDK 8.0 o superior](https://dotnet.microsoft.com/download)

### Pasos

1. Clona el repositorio:
```bash
git clone https://github.com/tuusuario/SID-A4-API-Basica-Server-Local-Unity.git
```

2. Navega a la carpeta del servidor:
```bash
cd Servidor
```

3. Instala las dependencias:
```bash
dotnet add package Newtonsoft.Json
```

4. Ejecuta el servidor:
```bash
dotnet run
```

5. El servidor estará escuchando en:
```
http://127.0.0.1:1234/
```

> ⚠️ **Importante:** El servidor debe estar corriendo antes de abrir la aplicación de Unity o el build WebGL local.

---

## ¿Cómo probar los endpoints?

Puedes usar [Postman](https://www.postman.com/) o cualquier cliente HTTP.

### Registro
```
POST http://127.0.0.1:1234/api/usuarios
Content-Type: application/json

{
    "username": "daniel",
    "password": "1234"
}
```

### Login
```
POST http://127.0.0.1:1234/api/auth/login
Content-Type: application/json

{
    "username": "daniel",
    "password": "1234"
}
```
Respuesta: `{ "usuario": {...}, "token": "xxxx-xxxx-xxxx" }`

### Actualizar score (requiere token)
```
PATCH http://127.0.0.1:1234/api/usuarios
Content-Type: application/json
x-token: xxxx-xxxx-xxxx

{
    "username": "daniel",
    "data": { "score": 500 }
}
```

### Listar usuarios (requiere token)
```
GET http://127.0.0.1:1234/api/usuarios
x-token: xxxx-xxxx-xxxx
```

---

## Demo en GitHub Pages

La aplicación Unity compilada a WebGL está disponible en:  
🔗 [Ver demo](https://DannieLudens.github.io/SID-A4-API-Basica-Server-Local-Unity/)

> **Nota:** La demo en GitHub Pages requiere que el servidor local esté corriendo en `http://127.0.0.1:1234` para funcionar correctamente.

---

## Mecanismo de Token

El sistema de autenticación funciona así:

1. El usuario hace login → el servidor genera un token único con `Guid.NewGuid()`
2. El token se guarda en un diccionario `Dictionary<string, string>` (token → username)
3. Las peticiones protegidas deben incluir el header `x-token` con el token
4. El servidor valida el token buscándolo en el diccionario
5. Si el token no existe → respuesta 401 (no autorizado)
6. El cliente (Unity) guarda el token en `PlayerPrefs` para persistirlo entre sesiones
