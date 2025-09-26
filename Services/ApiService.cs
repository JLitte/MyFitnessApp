using MyFitnessApp.Models;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.Maui.Storage;
using Fitness.Api.Models;

namespace MyFitnessApp.Services
{
    public class ApiService
    {
        private readonly HttpClient _httpClient;
        private string _currentBaseUrl;

        // URLs de servidor (ahora incluye Somee como prioridad)
        private readonly List<string> _possibleServerUrls = new()
        {
            "http://www.myfitnessapp.somee.com",  // URL de Somee (PRIORIDAD)
            "https://www.myfitnessapp.somee.com", // HTTPS de Somee (si está disponible)
            "http://192.168.1.107:5092",          // IP local para desarrollo
            "http://192.168.0.107:5092",          // Otras redes locales
            "http://10.0.0.107:5092"
        };

        public ApiService()
        {
            System.Diagnostics.Debug.WriteLine("[ApiService] Inicializando para producción...");

            var handler = new HttpClientHandler();

#if DEBUG
            handler.ServerCertificateCustomValidationCallback = (message, cert, chain, errors) => true;
            System.Diagnostics.Debug.WriteLine("[ApiService] Modo DEBUG: Ignorando certificados SSL");
#endif

#if ANDROID
            handler.ClientCertificateOptions = ClientCertificateOption.Manual;
            handler.ServerCertificateCustomValidationCallback = (httpRequestMessage, cert, cetChain, policyErrors) => true;
            System.Diagnostics.Debug.WriteLine("[ApiService] Configuración Android aplicada");
#endif

            _httpClient = new HttpClient(handler)
            {
                Timeout = TimeSpan.FromSeconds(30)
            };

            _httpClient.DefaultRequestHeaders.Add("User-Agent", "MyFitnessApp-MAUI/1.0");

            // CAMBIO PRINCIPAL: Inicializar con URL de Somee
            _currentBaseUrl = "http://www.myfitnessapp.somee.com";
            _httpClient.BaseAddress = new Uri(_currentBaseUrl);

            System.Diagnostics.Debug.WriteLine($"[ApiService] Inicializado con URL de producción: {_currentBaseUrl}");
        }

        // Detección automática de servidor (ahora incluye Somee)
        private async Task<string?> DetectServerAsync()
        {
            System.Diagnostics.Debug.WriteLine("[ApiService] Detectando mejor servidor disponible...");

            // Probar cada URL en orden de prioridad
            foreach (var serverUrl in _possibleServerUrls)
            {
                System.Diagnostics.Debug.WriteLine($"[ApiService] Probando servidor: {serverUrl}");
                if (await TestServerUrl(serverUrl))
                {
                    System.Diagnostics.Debug.WriteLine($"[ApiService] Servidor encontrado: {serverUrl}");
                    return serverUrl;
                }
            }

            System.Diagnostics.Debug.WriteLine("[ApiService] No se encontró servidor disponible");
            return null;
        }

        private async Task<bool> TestServerUrl(string serverUrl)
        {
            try
            {
                using var testClient = new HttpClient();
                testClient.Timeout = TimeSpan.FromSeconds(5); // Timeout más largo para conexiones de internet

                // Para Somee, probar el endpoint de Swagger
                var testUrl = serverUrl.Contains("somee.com")
                    ? $"{serverUrl}/swagger/index.html"
                    : $"{serverUrl}/swagger/index.html";

                var response = await testClient.GetAsync(testUrl);

                var isAvailable = response.IsSuccessStatusCode;
                System.Diagnostics.Debug.WriteLine($"[ApiService] {serverUrl}: {(isAvailable ? "DISPONIBLE" : "NO DISPONIBLE")} ({response.StatusCode})");

                return isAvailable;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[ApiService] Error probando {serverUrl}: {ex.Message}");
                return false;
            }
        }

        private string ExtractBaseUrlFromUrl(string url)
        {
            try
            {
                var uri = new Uri(url);
                return $"{uri.Scheme}://{uri.Host}";
            }
            catch
            {
                return "http://www.myfitnessapp.somee.com"; // Default a Somee
            }
        }

        private async Task EnsureCorrectServerAsync()
        {
            // Solo re-detectar si la conexión actual no funciona
            if (!await QuickConnectivityTest())
            {
                System.Diagnostics.Debug.WriteLine("[ApiService] Conexión falló, buscando servidor alternativo...");
                var detectedUrl = await DetectServerAsync();
                if (!string.IsNullOrEmpty(detectedUrl) && detectedUrl != _currentBaseUrl)
                {
                    _currentBaseUrl = detectedUrl;
                    _httpClient.BaseAddress = new Uri(_currentBaseUrl);
                    System.Diagnostics.Debug.WriteLine($"[ApiService] Servidor cambiado a: {_currentBaseUrl}");
                }
            }
        }

        private async Task<bool> QuickConnectivityTest()
        {
            try
            {
                using var testClient = new HttpClient();
                testClient.Timeout = TimeSpan.FromSeconds(3);

                // Probar endpoint específico según el tipo de servidor
                var testUrl = _currentBaseUrl.Contains("somee.com")
                    ? $"{_currentBaseUrl}/swagger/index.html"
                    : $"{_currentBaseUrl}/swagger/index.html";

                var response = await testClient.GetAsync(testUrl);

                System.Diagnostics.Debug.WriteLine($"[ApiService] Test conectividad: {response.StatusCode}");
                return response.IsSuccessStatusCode;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[ApiService] Test conectividad falló: {ex.Message}");
                return false;
            }
        }

        // Métodos públicos para manejo manual
        public async Task<bool> RefreshServerConnectionAsync()
        {
            System.Diagnostics.Debug.WriteLine("[ApiService] Forzando búsqueda de servidor...");

            var detectedUrl = await DetectServerAsync();
            if (!string.IsNullOrEmpty(detectedUrl))
            {
                _currentBaseUrl = detectedUrl;
                _httpClient.BaseAddress = new Uri(_currentBaseUrl);
                System.Diagnostics.Debug.WriteLine($"[ApiService] Servidor actualizado: {_currentBaseUrl}");
                return true;
            }

            return false;
        }

        public async Task<ServerConnectionInfo> GetConnectionInfoAsync()
        {
            var info = new ServerConnectionInfo
            {
                CurrentServerUrl = _currentBaseUrl,
                TestedAt = DateTime.Now
            };

            try
            {
                // Test conexión actual
                info.CanReachServer = await TestServerUrl(_currentBaseUrl);

                // Buscar otros servidores disponibles
                foreach (var serverUrl in _possibleServerUrls)
                {
                    if (await TestServerUrl(serverUrl))
                    {
                        info.AvailableServerIPs.Add(ExtractBaseUrlFromUrl(serverUrl));
                    }
                }

                // Información del servidor actual
                info.DeviceIP = "N/A (Servidor público)";
                info.NetworkSSID = info.CurrentServerUrl.Contains("somee.com") ? "Internet (Somee)" : "Red local";

            }
            catch (Exception ex)
            {
                info.LastError = ex.Message;
                System.Diagnostics.Debug.WriteLine($"[ApiService] Error obteniendo info conexión: {ex.Message}");
            }

            return info;
        }

        public string GetCurrentServerInfo()
        {
            var serverType = _currentBaseUrl.Contains("somee.com") ? "Producción (Somee)" :
                           _currentBaseUrl.Contains("192.168") ? "Local (Desarrollo)" : "Desconocido";
            return $"Servidor: {serverType} ({_currentBaseUrl})";
        }

        // Preparar cliente para requests autenticados
        private async Task PrepareClientAsync()
        {
            var token = await SecureStorage.GetAsync("access_token");
            _httpClient.DefaultRequestHeaders.Authorization =
                string.IsNullOrEmpty(token) ? null : new AuthenticationHeaderValue("Bearer", token);

            if (!string.IsNullOrEmpty(token))
                System.Diagnostics.Debug.WriteLine("[ApiService] Token configurado para autenticación");
        }

        private async Task<HttpResponseMessage> MakeAuthRequestAsync(Func<Task<HttpResponseMessage>> request)
        {
            await PrepareClientAsync();
            var response = await request();

            if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
            {
                System.Diagnostics.Debug.WriteLine("[ApiService] Token expirado, intentando refresh...");
                if (await RefreshTokenAsync())
                {
                    await PrepareClientAsync();
                    response = await request();
                    System.Diagnostics.Debug.WriteLine("[ApiService] Request reintentado después de refresh token");
                }
            }
            return response;
        }

        // Verificación básica de conexión
        public async Task<bool> CheckConnectionAsync()
        {
            System.Diagnostics.Debug.WriteLine("[ApiService] Verificando conexión...");
            try
            {
                var response = await _httpClient.GetAsync("api/auth/validate");
                var isConnected = response.IsSuccessStatusCode || response.StatusCode == System.Net.HttpStatusCode.Unauthorized;
                System.Diagnostics.Debug.WriteLine($"[ApiService] Conexión: {(isConnected ? "OK" : "FAIL")} - {response.StatusCode}");
                return isConnected;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[ApiService] Error verificando conexión: {ex.Message}");
                return false;
            }
        }

        // AUTH METHODS
        public async Task<LoginResponse?> LoginAsync(LoginRequest request)
        {
            System.Diagnostics.Debug.WriteLine($"[ApiService] LOGIN - Usuario: {request.Email} | Servidor: {_currentBaseUrl}");
            await EnsureCorrectServerAsync();

            try
            {
                var response = await _httpClient.PostAsJsonAsync("api/auth/login", request);

                if (!response.IsSuccessStatusCode)
                {
                    var errorContent = await response.Content.ReadAsStringAsync();
                    System.Diagnostics.Debug.WriteLine($"[ApiService] LOGIN FAILED - {response.StatusCode}: {errorContent}");
                    return null;
                }

                var result = await response.Content.ReadFromJsonAsync<LoginResponse>();
                if (result != null)
                {
                    await SecureStorage.SetAsync("access_token", result.AccessToken);
                    await SecureStorage.SetAsync("refresh_token", result.RefreshToken);
                    System.Diagnostics.Debug.WriteLine("[ApiService] LOGIN SUCCESS - Tokens guardados");
                }
                return result;
            }
            catch (HttpRequestException ex)
            {
                System.Diagnostics.Debug.WriteLine($"[ApiService] LOGIN ERROR - Conexión: {ex.Message}");

                // Intentar con servidor alternativo
                if (await RefreshServerConnectionAsync())
                {
                    System.Diagnostics.Debug.WriteLine("[ApiService] Reintentando login con servidor alternativo...");
                    try
                    {
                        var response = await _httpClient.PostAsJsonAsync("api/auth/login", request);
                        if (response.IsSuccessStatusCode)
                        {
                            var result = await response.Content.ReadFromJsonAsync<LoginResponse>();
                            if (result != null)
                            {
                                await SecureStorage.SetAsync("access_token", result.AccessToken);
                                await SecureStorage.SetAsync("refresh_token", result.RefreshToken);
                                System.Diagnostics.Debug.WriteLine("[ApiService] LOGIN SUCCESS - En reintento");
                            }
                            return result;
                        }
                    }
                    catch (Exception retryEx)
                    {
                        System.Diagnostics.Debug.WriteLine($"[ApiService] Reintento login falló: {retryEx.Message}");
                    }
                }

                throw new HttpRequestException($"No se puede conectar al servidor. Verifica tu conexión a internet.", ex);
            }
        }

        public async Task<bool> RefreshTokenAsync()
        {
            System.Diagnostics.Debug.WriteLine("[ApiService] REFRESH TOKEN");
            try
            {
                var refreshToken = await SecureStorage.GetAsync("refresh_token");
                if (string.IsNullOrEmpty(refreshToken))
                {
                    System.Diagnostics.Debug.WriteLine("[ApiService] No hay refresh token");
                    return false;
                }

                var response = await _httpClient.PostAsJsonAsync("api/auth/refresh", new { RefreshToken = refreshToken });
                if (!response.IsSuccessStatusCode)
                {
                    System.Diagnostics.Debug.WriteLine($"[ApiService] Refresh token failed: {response.StatusCode}");
                    return false;
                }

                var newTokens = await response.Content.ReadFromJsonAsync<LoginResponse>();
                if (newTokens != null)
                {
                    await SecureStorage.SetAsync("access_token", newTokens.AccessToken);
                    await SecureStorage.SetAsync("refresh_token", newTokens.RefreshToken);
                    System.Diagnostics.Debug.WriteLine("[ApiService] Tokens actualizados");
                    return true;
                }
                return false;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[ApiService] Error refresh token: {ex.Message}");
                return false;
            }
        }

        public async Task<bool> RegisterAsync(RegisterRequest request)
        {
            System.Diagnostics.Debug.WriteLine($"[ApiService] REGISTER - Usuario: {request.Email}");
            try
            {
                var response = await _httpClient.PostAsJsonAsync("api/auth/register", request);

                if (!response.IsSuccessStatusCode)
                {
                    var errorContent = await response.Content.ReadAsStringAsync();
                    System.Diagnostics.Debug.WriteLine($"[ApiService] REGISTER FAILED - {errorContent}");
                }
                else
                {
                    System.Diagnostics.Debug.WriteLine("[ApiService] REGISTER SUCCESS");
                }

                return response.IsSuccessStatusCode;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[ApiService] REGISTER ERROR: {ex.Message}");
                throw;
            }
        }

        public async Task<bool> ValidateTokenAsync(string token)
        {
            System.Diagnostics.Debug.WriteLine("[ApiService] VALIDATE TOKEN");
            try
            {
                var response = await _httpClient.PostAsJsonAsync("api/auth/validate", token);
                System.Diagnostics.Debug.WriteLine($"[ApiService] Token validation: {response.StatusCode}");
                return response.IsSuccessStatusCode;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[ApiService] Token validation error: {ex.Message}");
                return false;
            }
        }

        public async Task<bool> ConfirmEmailAsync(ConfirmEmailDto dto)
        {
            System.Diagnostics.Debug.WriteLine($"[ApiService] CONFIRM EMAIL - User: {dto.UserId}");
            try
            {
                var response = await _httpClient.PostAsJsonAsync("api/auth/confirm-email", dto);
                System.Diagnostics.Debug.WriteLine($"[ApiService] Email confirmation: {response.StatusCode}");
                return response.IsSuccessStatusCode;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[ApiService] Confirm email error: {ex.Message}");
                return false;
            }
        }

        // PROFILE METHODS
        public async Task<UserProfile?> GetProfileAsync()
        {
            System.Diagnostics.Debug.WriteLine("[ApiService] GET PROFILE");
            try
            {
                var response = await MakeAuthRequestAsync(() => _httpClient.GetAsync("api/profile"));
                if (response.IsSuccessStatusCode)
                {
                    var profile = await response.Content.ReadFromJsonAsync<UserProfile>();
                    System.Diagnostics.Debug.WriteLine($"[ApiService] Profile loaded: {profile?.UserName}");
                    return profile;
                }
                System.Diagnostics.Debug.WriteLine($"[ApiService] Get profile failed: {response.StatusCode}");
                return null;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[ApiService] Get profile error: {ex.Message}");
                return null;
            }
        }

        public async Task<UserProfile?> UpdateProfileAsync(UpdateProfileRequest request)
        {
            System.Diagnostics.Debug.WriteLine("[ApiService] UPDATE PROFILE");
            try
            {
                var response = await MakeAuthRequestAsync(() => _httpClient.PutAsJsonAsync("api/profile", request));
                if (response.IsSuccessStatusCode)
                {
                    var profile = await response.Content.ReadFromJsonAsync<UserProfile>();
                    System.Diagnostics.Debug.WriteLine("[ApiService] Profile updated successfully");
                    return profile;
                }
                System.Diagnostics.Debug.WriteLine($"[ApiService] Update profile failed: {response.StatusCode}");
                return null;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[ApiService] Update profile error: {ex.Message}");
                return null;
            }
        }

        public async Task<bool> ChangePasswordAsync(ChangePasswordRequest request)
        {
            System.Diagnostics.Debug.WriteLine("[ApiService] CHANGE PASSWORD");
            try
            {
                var response = await MakeAuthRequestAsync(() => _httpClient.PostAsJsonAsync("api/profile/change-password", request));
                System.Diagnostics.Debug.WriteLine($"[ApiService] Change password: {response.StatusCode}");
                return response.IsSuccessStatusCode;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[ApiService] Change password error: {ex.Message}");
                return false;
            }
        }

        // WORKOUT METHODS
        public async Task<List<Workout>> GetWorkoutsAsync(DateTime? from = null, DateTime? to = null)
        {
            System.Diagnostics.Debug.WriteLine("[ApiService] GET WORKOUTS");
            try
            {
                var query = "";
                if (from.HasValue || to.HasValue)
                {
                    var queryParams = new List<string>();
                    if (from.HasValue) queryParams.Add($"from={from.Value:yyyy-MM-dd}");
                    if (to.HasValue) queryParams.Add($"to={to.Value:yyyy-MM-dd}");
                    query = "?" + string.Join("&", queryParams);
                }

                var response = await MakeAuthRequestAsync(() => _httpClient.GetAsync($"api/workouts{query}"));
                if (response.IsSuccessStatusCode)
                {
                    var workouts = await response.Content.ReadFromJsonAsync<List<Workout>>() ?? new List<Workout>();
                    System.Diagnostics.Debug.WriteLine($"[ApiService] Workouts loaded: {workouts.Count}");
                    return workouts;
                }
                System.Diagnostics.Debug.WriteLine($"[ApiService] Get workouts failed: {response.StatusCode}");
                return new List<Workout>();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[ApiService] Get workouts error: {ex.Message}");
                return new List<Workout>();
            }
        }

        public async Task<Workout?> GetWorkoutByIdAsync(int id)
        {
            System.Diagnostics.Debug.WriteLine($"[ApiService] GET WORKOUT {id}");
            try
            {
                var response = await MakeAuthRequestAsync(() => _httpClient.GetAsync($"api/workouts/{id}"));
                if (response.IsSuccessStatusCode)
                {
                    var workout = await response.Content.ReadFromJsonAsync<Workout>();
                    System.Diagnostics.Debug.WriteLine($"[ApiService] Workout loaded: {workout?.ExerciseType}");
                    return workout;
                }
                return null;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[ApiService] Get workout error: {ex.Message}");
                return null;
            }
        }

        public async Task<Workout?> CreateWorkoutAsync(CreateWorkoutRequest request)
        {
            System.Diagnostics.Debug.WriteLine($"[ApiService] CREATE WORKOUT - {request.ExerciseType}");
            try
            {
                var response = await MakeAuthRequestAsync(() => _httpClient.PostAsJsonAsync("api/workouts", request));
                if (response.IsSuccessStatusCode)
                {
                    var workout = await response.Content.ReadFromJsonAsync<Workout>();
                    System.Diagnostics.Debug.WriteLine($"[ApiService] Workout created: {workout?.Id}");
                    return workout;
                }
                System.Diagnostics.Debug.WriteLine($"[ApiService] Create workout failed: {response.StatusCode}");
                return null;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[ApiService] Create workout error: {ex.Message}");
                return null;
            }
        }

        public async Task<Workout?> UpdateWorkoutAsync(int id, UpdateWorkoutRequest request)
        {
            System.Diagnostics.Debug.WriteLine($"[ApiService] UPDATE WORKOUT {id}");
            try
            {
                var response = await MakeAuthRequestAsync(() => _httpClient.PutAsJsonAsync($"api/workouts/{id}", request));
                if (response.IsSuccessStatusCode)
                {
                    var workout = await response.Content.ReadFromJsonAsync<Workout>();
                    System.Diagnostics.Debug.WriteLine("[ApiService] Workout updated successfully");
                    return workout;
                }
                return null;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[ApiService] Update workout error: {ex.Message}");
                return null;
            }
        }

        public async Task<bool> DeleteWorkoutAsync(int id)
        {
            System.Diagnostics.Debug.WriteLine($"[ApiService] DELETE WORKOUT {id}");
            try
            {
                var response = await MakeAuthRequestAsync(() => _httpClient.DeleteAsync($"api/workouts/{id}"));
                var success = response.IsSuccessStatusCode;
                System.Diagnostics.Debug.WriteLine($"[ApiService] Delete workout: {(success ? "SUCCESS" : "FAILED")}");
                return success;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[ApiService] Delete workout error: {ex.Message}");
                return false;
            }
        }

        public async Task<List<Workout>> GetWorkoutsByDayAsync(DateTime date)
        {
            System.Diagnostics.Debug.WriteLine($"[ApiService] GET WORKOUTS BY DAY - {date:yyyy-MM-dd}");
            try
            {
                var response = await MakeAuthRequestAsync(() => _httpClient.GetAsync($"api/workouts/day/{date:yyyy-MM-dd}"));
                if (response.IsSuccessStatusCode)
                {
                    var workouts = await response.Content.ReadFromJsonAsync<List<Workout>>() ?? new List<Workout>();
                    System.Diagnostics.Debug.WriteLine($"[ApiService] Day workouts loaded: {workouts.Count}");
                    return workouts;
                }
                return new List<Workout>();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[ApiService] Get workouts by day error: {ex.Message}");
                return new List<Workout>();
            }
        }

        public void Dispose()
        {
            System.Diagnostics.Debug.WriteLine("[ApiService] Disposing...");
            _httpClient?.Dispose();
        }
    }

    // Clase para información de conexión
    public class ServerConnectionInfo
    {
        public string CurrentServerUrl { get; set; } = string.Empty;
        public string DeviceIP { get; set; } = string.Empty;
        public string NetworkSSID { get; set; } = string.Empty;
        public bool CanReachServer { get; set; }
        public List<string> AvailableServerIPs { get; set; } = new();
        public DateTime TestedAt { get; set; }
        public string? LastError { get; set; }

        public string GetSummary()
        {
            var status = CanReachServer ? "Conectado" : "Sin conexión";
            return $"Estado: {status} | Servidor: {CurrentServerUrl}";
        }
    }
}