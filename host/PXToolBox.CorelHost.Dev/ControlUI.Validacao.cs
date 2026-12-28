using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using PXToolBox.Outputs.Tools;
using PXToolBoxDev.Corel;
using PXToolBoxDev.Integrations;

namespace PXToolBoxDev
{
    // Seção "Validação" do painel (ver ControlUI.xaml: ValidationSection) — "PX Validator" (MVP).
    public partial class ControlUI
    {
        private Validation.PxValidatorWindow? _validatorWindow;

        private void OnOpenValidator(object sender, RoutedEventArgs e)
        {
            if (_validatorWindow == null)
            {
                _validatorWindow = new Validation.PxValidatorWindow(new PxValidatorHost(this));
                _validatorWindow.Closed += (_, _) => _validatorWindow = null;
                _validatorWindow.Show();
            }

            _validatorWindow.Activate();
        }

        private sealed class PxValidatorHost : Validation.IPxValidatorHost
        {
            private readonly ControlUI _panel;

            public PxValidatorHost(ControlUI panel) => _panel = panel;

            public PxValidatorReport? Validate(PxValidatorOptions options, out string message)
            {
                message = "";
                try
                {
                    if (_panel._app == null) _panel.Connect();
                    var document = _panel._app?.ActiveDocument;
                    if (_panel._app == null || document == null)
                    {
                        message = "abra o documento de trabalho no Corel.";
                        return null;
                    }

                    var page = new CorelDocumentAdapter(document).ActivePage;
                    return new PxValidatorService().Validate(page, options);
                }
                catch (Exception ex)
                {
                    message = $"não foi possível validar o documento — {ex.Message}";
                    return null;
                }
            }

            public IReadOnlyList<string> ReadKnownTecidoNames() =>
                TecidoRegistryStore.LoadAll().Select(t => t.Name).ToList();
        }
    }
}
