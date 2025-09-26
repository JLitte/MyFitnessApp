using MyFitnessApp.Models;

namespace MyFitnessApp.Services;

public class AuthService
{
    private readonly ApiService _api;
    private LoginResponse? _currentUser;
    private bool _isAuthenticated = false;
    private bool _isInitialized = false;

    // 👇 Evento para notificar cambios de login/logout
    public event Action? AuthStateChanged;

    public AuthService(ApiService api) => _api = api;

    public bool IsAuthenticated => _isAuthenticated;
    public LoginResponse? CurrentUser => _currentUser;

    public async Task<LoginResponse?> LoginAsync(string email, string password)
    {
        try
        {
            var loginRequest = new LoginRequest { Email = email, Password = password };
            var result = await _api.LoginAsync(loginRequest);

            if (result != null)
            {
                _currentUser = result;
                _isAuthenticated = true;

                // Guardar tokens si existen
                if (!string.IsNullOrEmpty(result.AccessToken))
                    await SecureStorage.SetAsync("access_token", result.AccessToken);

                if (!string.IsNullOrEmpty(result.RefreshToken))
                    await SecureStorage.SetAsync("refresh_token", result.RefreshToken);

                // 🔔 Notificar al layout que hubo login
                AuthStateChanged?.Invoke();
            }

            return result;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Login error: {ex.Message}");
            return null;
        }
    }

    public async Task LogoutAsync()
    {
        _currentUser = null;
        _isAuthenticated = false;

        try
        {
            // 🔥 LIMPIAR COMPLETAMENTE todos los tokens
            SecureStorage.Remove("access_token");
            SecureStorage.Remove("refresh_token");
            SecureStorage.RemoveAll(); // Por si hay otros datos cached
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Logout error: {ex.Message}");
        }

        // 🔔 Notificar al layout que hubo logout
        AuthStateChanged?.Invoke();
    }

    public async Task<bool> InitializeAsync()
    {
        // Solo inicializar una vez
        if (_isInitialized) return _isAuthenticated;

        try
        {
            // 🔥 CAMBIO IMPORTANTE: Verificar si hay tokens válidos al iniciar la app
            var accessToken = await SecureStorage.GetAsync("access_token");

            if (!string.IsNullOrEmpty(accessToken))
            {
                // Verificar si el token es válido con el servidor
                bool isTokenValid = await _api.ValidateTokenAsync(accessToken);

                if (isTokenValid)
                {
                    // Token válido - mantener sesión iniciada
                    _isAuthenticated = true;
                    // Podrías también obtener datos del usuario aquí si es necesario
                    _currentUser = new LoginResponse { AccessToken = accessToken };
                }
                else
                {
                    // Token inválido - limpiar todo
                    await ClearAllTokens();
                    _isAuthenticated = false;
                    _currentUser = null;
                }
            }
            else
            {
                // No hay tokens - usuario no autenticado
                _isAuthenticated = false;
                _currentUser = null;
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Initialize auth error: {ex.Message}");
            // En caso de error, limpiar todo por seguridad
            await ClearAllTokens();
            _isAuthenticated = false;
            _currentUser = null;
        }

        _isInitialized = true;

        // 🔔 Notificar el estado actual
        AuthStateChanged?.Invoke();

        return _isAuthenticated;
    }

    // 🔥 NUEVO: Método para garantizar logout completo al cerrar la app
    public async Task ForceLogoutOnAppCloseAsync()
    {
        await ClearAllTokens();
        _isAuthenticated = false;
        _currentUser = null;
        _isInitialized = false;
    }

    private async Task ClearAllTokens()
    {
        try
        {
            SecureStorage.Remove("access_token");
            SecureStorage.Remove("refresh_token");
            SecureStorage.RemoveAll();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Clear tokens error: {ex.Message}");
        }
    }
}