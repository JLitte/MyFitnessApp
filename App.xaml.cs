namespace MyFitnessApp
{
    public partial class App : Application
    {
        public App()
        {
            InitializeComponent();
        }

        protected override Window CreateWindow(IActivationState? activationState)
        {
            var window = new Window(new MainPage()) { Title = "MyFitnessApp" };

            // 🔥 IMPORTANTE: Limpiar tokens al cerrar la aplicación
            window.Destroying += (sender, e) =>
            {
                try
                {
                    // Limpiar TODOS los tokens al cerrar la aplicación
                    SecureStorage.Remove("access_token");
                    SecureStorage.Remove("refresh_token");
                    SecureStorage.RemoveAll(); // Por seguridad extra

                    System.Diagnostics.Debug.WriteLine("✅ Tokens cleared on app close");
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"❌ Error clearing storage on app close: {ex.Message}");
                }
            };

            return window;
        }

        // 🔥 ADICIONAL: También limpiar cuando la app se suspende/minimiza
        protected override void OnSleep()
        {
            try
            {
                // Limpiar tokens cuando la app pasa a segundo plano
                SecureStorage.Remove("access_token");
                SecureStorage.Remove("refresh_token");
                System.Diagnostics.Debug.WriteLine("✅ Tokens cleared on app sleep");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ Error clearing tokens on sleep: {ex.Message}");
            }

            base.OnSleep();
        }
    }
}