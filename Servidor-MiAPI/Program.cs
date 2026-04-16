using Newtonsoft.Json;
using System.Net;
using System.Text;

// ====================================================
// CONFIGURACIÓN DEL SERVIDOR
// ====================================================
string ip = "127.0.0.1";
int port = 1234;

// ====================================================
// "BASE DE DATOS" EN MEMORIA
// ====================================================
// Lista de usuarios (simula una base de datos)
List<Usuario> MisUsuarios = new List<Usuario>();
MisUsuarios.Add(new Usuario { username = "manolo", password = "12345", _id = "1234567890" });

// Diccionario de tokens activos: token -> username
// Cuando alguien hace login, generamos un token y lo guardamos aquí
// Cuando alguien hace una petición protegida, verificamos que el token exista aquí
Dictionary<string, string> TokensActivos = new Dictionary<string, string>();

// ====================================================
// INICIAR EL SERVIDOR HTTP
// ====================================================
HttpListener listener = new HttpListener();
listener.Prefixes.Add($"http://{ip}:{port}/");

listener.Start();
Console.WriteLine($"===========================================");
Console.WriteLine($"  Servidor API iniciado");
Console.WriteLine($"  Escuchando en http://{ip}:{port}/");
Console.WriteLine($"===========================================");
Console.WriteLine();

while (true)
{
    var context = await listener.GetContextAsync();
    HandleRequest(context);
}

// ====================================================
// MANEJADOR PRINCIPAL DE PETICIONES
// ====================================================
async void HandleRequest(HttpListenerContext context)
{
    var request = context.Request;
    var response = context.Response;

    // Agregar headers CORS para que Unity WebGL pueda conectarse
    response.Headers.Add("Access-Control-Allow-Origin", "*");
    response.Headers.Add("Access-Control-Allow-Methods", "GET, POST, PATCH, PUT, DELETE, OPTIONS");
    response.Headers.Add("Access-Control-Allow-Headers", "Content-Type, x-token");

    // Manejar peticiones OPTIONS (preflight de CORS)
    if (request.HttpMethod == "OPTIONS")
    {
        SendResponse("", 200, response);
        return;
    }

    string rawUrl = request.RawUrl ?? "";
    string method = request.HttpMethod;

    Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] {method} {rawUrl}");

    // ============================================================
    // ENDPOINT 1: REGISTRO — POST /api/usuarios
    // ============================================================
    // El cliente envía { username, password } en el body
    // El servidor valida, crea el usuario y responde con los datos
    if (method == "POST" && rawUrl == "/api/usuarios")
    {
        string requestBody = await ReadBody(request);
        AuthData authData = JsonConvert.DeserializeObject<AuthData>(requestBody);

        // Validar que el body tenga el formato correcto
        if (authData == null)
        {
            SendResponse(JsonConvert.SerializeObject(
                new ErrorMessage { msg = "Debe enviar el objeto en formato JSON" }), 400, response);
            return;
        }
        // Validar que venga el username
        if (string.IsNullOrEmpty(authData.username))
        {
            SendResponse(JsonConvert.SerializeObject(
                new ErrorMessage { msg = "Debe enviar el campo username en la petición", field = "username" }), 400, response);
            return;
        }
        // Validar que venga el password
        if (string.IsNullOrEmpty(authData.password))
        {
            SendResponse(JsonConvert.SerializeObject(
                new ErrorMessage { msg = "Debe enviar el campo password en la petición", field = "password" }), 400, response);
            return;
        }
        // Validar que el username no exista ya
        if (MisUsuarios.Any(user => user.username == authData.username))
        {
            SendResponse(JsonConvert.SerializeObject(
                new ErrorMessage { msg = "Ya existe un usuario con ese username", field = "username" }), 400, response);
            return;
        }

        // Crear el nuevo usuario
        Usuario newUser = new Usuario
        {
            username = authData.username,
            password = authData.password,
            _id = Guid.NewGuid().ToString(),
            data = new UserData { score = 0 }
        };
        MisUsuarios.Add(newUser);

        Console.WriteLine($"  → Usuario registrado: {newUser.username}");

        string jsonResponse = JsonConvert.SerializeObject(new RegistroResponse(newUser));
        SendResponse(jsonResponse, 200, response);
        return;
    }

    // ============================================================
    // ENDPOINT 2: LOGIN — POST /api/auth/login
    // ============================================================
    // El cliente envía { username, password }
    // El servidor valida las credenciales y devuelve un TOKEN
    if (method == "POST" && rawUrl == "/api/auth/login")
    {
        string requestBody = await ReadBody(request);
        AuthData authData = JsonConvert.DeserializeObject<AuthData>(requestBody);

        // Validaciones del body
        if (authData == null)
        {
            SendResponse(JsonConvert.SerializeObject(
                new ErrorMessage { msg = "Debe enviar el objeto en formato JSON" }), 400, response);
            return;
        }
        if (string.IsNullOrEmpty(authData.username))
        {
            SendResponse(JsonConvert.SerializeObject(
                new ErrorMessage { msg = "Debe enviar el campo username en la petición", field = "username" }), 400, response);
            return;
        }
        if (string.IsNullOrEmpty(authData.password))
        {
            SendResponse(JsonConvert.SerializeObject(
                new ErrorMessage { msg = "Debe enviar el campo password en la petición", field = "password" }), 400, response);
            return;
        }

        // Verificar que el usuario exista
        if (!MisUsuarios.Any(user => user.username == authData.username))
        {
            SendResponse(JsonConvert.SerializeObject(
                new ErrorMessage { msg = "Usuario o contraseña no son correctos - correo" }), 400, response);
            return;
        }

        Usuario userDb = MisUsuarios.First(user => user.username == authData.username);

        // Verificar la contraseña
        if (userDb.password != authData.password)
        {
            SendResponse(JsonConvert.SerializeObject(
                new ErrorMessage { msg = "Usuario o contraseña no son correctos - password" }), 400, response);
            return;
        }

        // GENERAR EL TOKEN
        // Usamos Guid para crear un string único e irrepetible
        string token = Guid.NewGuid().ToString();

        // Guardar el token asociado al username
        TokensActivos[token] = userDb.username;

        Console.WriteLine($"  → Login exitoso: {userDb.username} (token: {token.Substring(0, 8)}...)");

        // Responder con el usuario Y el token
        var loginResponse = new LoginResponse(userDb, token);
        SendResponse(JsonConvert.SerializeObject(loginResponse), 200, response);
        return;
    }

    // ============================================================
    // ENDPOINT 3: ACTUALIZAR USUARIO — PATCH /api/usuarios
    // ============================================================
    // El cliente envía { username, data: { score: 123 } } en el body
    // Requiere header x-token
    if (method == "PATCH" && rawUrl == "/api/usuarios")
    {
        // Validar el token
        string tokenValidation = ValidarToken(request, TokensActivos);
        if (tokenValidation == null)
        {
            SendResponse(JsonConvert.SerializeObject(
                new ErrorMessage { msg = "Error de autenticación - token" }), 401, response);
            return;
        }

        string requestBody = await ReadBody(request);
        UpdateRequest updateData = JsonConvert.DeserializeObject<UpdateRequest>(requestBody);

        // Validar el body
        if (updateData == null || string.IsNullOrEmpty(updateData.username))
        {
            SendResponse(JsonConvert.SerializeObject(
                new ErrorMessage { msg = "Error en la request" }), 400, response);
            return;
        }

        // Verificar que el usuario exista
        if (!MisUsuarios.Any(user => user.username == updateData.username))
        {
            SendResponse(JsonConvert.SerializeObject(
                new ErrorMessage { msg = "No existe usuario con ese username" }), 400, response);
            return;
        }

        // Actualizar los datos del usuario
        Usuario userDb = MisUsuarios.First(user => user.username == updateData.username);
        if (updateData.data != null)
        {
            if (userDb.data == null) userDb.data = new UserData();
            userDb.data.score = updateData.data.score;
        }

        Console.WriteLine($"  → Score actualizado: {userDb.username} = {userDb.data.score}");

        string jsonResponse = JsonConvert.SerializeObject(new RegistroResponse(userDb));
        SendResponse(jsonResponse, 200, response);
        return;
    }

    // ============================================================
    // ENDPOINT 4: LISTAR USUARIOS — GET /api/usuarios
    // ============================================================
    // Devuelve la lista de todos los usuarios
    // Requiere header x-token
    if (method == "GET" && rawUrl == "/api/usuarios")
    {
        // Validar el token
        string tokenValidation = ValidarToken(request, TokensActivos);
        if (tokenValidation == null)
        {
            SendResponse(JsonConvert.SerializeObject(
                new ErrorMessage { msg = "Error de autenticación - token" }), 401, response);
            return;
        }

        // Crear la lista de usuarios sin el password (por seguridad)
        var usuariosDto = MisUsuarios.Select(u => new UsuarioDto
        {
            _id = u._id,
            username = u.username,
            estado = u.estado,
            data = u.data ?? new UserData()
        }).ToList();

        Console.WriteLine($"  → Listando {usuariosDto.Count} usuarios");

        string jsonResponse = JsonConvert.SerializeObject(usuariosDto);
        SendResponse(jsonResponse, 200, response);
        return;
    }

    // ============================================================
    // ENDPOINT 5: OBTENER PERFIL — GET /api/usuarios/{username}
    // ============================================================
    // Devuelve los datos de un usuario específico
    // Requiere header x-token
    if (method == "GET" && rawUrl.StartsWith("/api/usuarios/") && rawUrl != "/api/usuarios/")
    {
        // Validar el token
        string tokenValidation = ValidarToken(request, TokensActivos);
        if (tokenValidation == null)
        {
            SendResponse(JsonConvert.SerializeObject(
                new ErrorMessage { msg = "Error de autenticación - token" }), 401, response);
            return;
        }

        // Extraer el username de la URL
        // Si la URL es /api/usuarios/daniel, extraemos "daniel"
        string username = rawUrl.Substring("/api/usuarios/".Length);

        // Buscar el usuario
        if (!MisUsuarios.Any(user => user.username == username))
        {
            SendResponse(JsonConvert.SerializeObject(
                new ErrorMessage { msg = "No existe usuario con ese username" }), 400, response);
            return;
        }

        Usuario userDb = MisUsuarios.First(user => user.username == username);

        Console.WriteLine($"  → Perfil consultado: {userDb.username}");

        string jsonResponse = JsonConvert.SerializeObject(new RegistroResponse(userDb));
        SendResponse(jsonResponse, 200, response);
        return;
    }

    // ============================================================
    // RUTA NO ENCONTRADA
    // ============================================================
    SendResponse(JsonConvert.SerializeObject(
        new ErrorMessage { msg = "Ruta no encontrada" }), 404, response);
}

// ====================================================
// FUNCIONES AUXILIARES
// ====================================================

// Leer el body de la petición
async Task<string> ReadBody(HttpListenerRequest request)
{
    var reader = new StreamReader(request.InputStream, request.ContentEncoding);
    return await reader.ReadToEndAsync();
}

// Enviar respuesta al cliente
async void SendResponse(string content, int statusCode, HttpListenerResponse response)
{
    try
    {
        int contentLength = Encoding.UTF8.GetByteCount(content);
        response.ContentLength64 = contentLength;
        response.StatusCode = statusCode;
        response.ContentType = "application/json";

        var output = response.OutputStream;
        var buffer = Encoding.UTF8.GetBytes(content);

        await output.WriteAsync(buffer, 0, buffer.Length);
        output.Close();
    }
    catch (Exception ex)
    {
        Console.WriteLine($"  ✗ Error enviando respuesta: {ex.Message}");
    }
}

// VALIDAR TOKEN
// Revisa si la petición trae el header "x-token" y si ese token existe
// en nuestro diccionario de tokens activos.
// Retorna el username asociado al token, o null si no es válido.
string ValidarToken(HttpListenerRequest request, Dictionary<string, string> tokensActivos)
{
    // Obtener el header x-token
    string token = request.Headers["x-token"];

    // Si no viene el header, no está autenticado
    if (string.IsNullOrEmpty(token))
    {
        Console.WriteLine("  ✗ Petición sin token");
        return null;
    }

    // Si el token no existe en nuestro diccionario, no es válido
    if (!tokensActivos.ContainsKey(token))
    {
        Console.WriteLine("  ✗ Token inválido");
        return null;
    }

    // Token válido, retornar el username asociado
    return tokensActivos[token];
}

// ====================================================
// CLASES (Modelos de datos)
// ====================================================

// Datos que envía el cliente para registro y login
class AuthData
{
    public string username;
    public string password;
}

// Mensaje de error estándar
class ErrorMessage
{
    public string msg;
    public string field;
}

// Modelo completo del usuario (incluye password, solo uso interno)
class Usuario
{
    public string _id;
    public string username;
    public string password;
    public bool estado = true;
    public UserData data;
}

// Modelo del usuario SIN password (lo que se envía al cliente)
class UsuarioDto
{
    public string _id;
    public string username;
    public bool estado = true;
    public UserData data = new UserData();
}

// Datos adicionales del usuario (score del juego)
class UserData
{
    public int score;
}

// Datos que envía el cliente para actualizar usuario
class UpdateRequest
{
    public string username;
    public UserData data;
}

// Respuesta estándar de registro y perfil
class RegistroResponse
{
    public UsuarioDto usuario;

    public RegistroResponse(Usuario _usuario)
    {
        this.usuario = new UsuarioDto
        {
            username = _usuario.username,
            _id = _usuario._id,
            data = _usuario.data ?? new UserData(),
            estado = true
        };
    }
}

// Respuesta de login (incluye token)
class LoginResponse
{
    public UsuarioDto usuario;
    public string token;

    public LoginResponse(Usuario _usuario, string _token)
    {
        this.usuario = new UsuarioDto
        {
            username = _usuario.username,
            _id = _usuario._id,
            data = _usuario.data ?? new UserData(),
            estado = true
        };
        this.token = _token;
    }
}
