using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using MudBlazor;
using StockApp.Shared.Dtos;

namespace StockApp.Web.Dialogs
{
    public partial class AppParameterValueDialog
    {
        [CascadingParameter] private IMudDialogInstance MudDialog { get; set; } = default!;

        /// <summary>Nilai yang diubah. Kosong (null) berarti nilai baru.</summary>
        [Parameter] public AppParameterValueDto? Model { get; set; }

        /// <summary>Nilai lain pada parameter yang sama, untuk mencegah nilai kembar.</summary>
        [Parameter] public List<string> OtherValues { get; set; } = [];

        private string value = "";
        private string? label;
        private string? error;

        protected override void OnInitialized()
        {
            value = Model?.Value ?? "";
            label = Model?.Label;
        }

        private void OnKeyDown(KeyboardEventArgs e)
        {
            if (e.Key == "Enter") Save();
        }

        private void Save()
        {
            var v = (value ?? "").Trim();
            error = null;

            if (v.Length == 0)
                error = "Nilai wajib diisi.";
            else if (OtherValues.Any(o => string.Equals(o, v, StringComparison.OrdinalIgnoreCase)))
                error = "Nilai ini sudah ada.";

            if (error is not null) return;

            MudDialog.Close(DialogResult.Ok(new AppParameterValueDto
            {
                Id = Model?.Id ?? 0,
                Value = v,
                Label = string.IsNullOrWhiteSpace(label) ? null : label.Trim(),
            }));
        }

        private void Cancel() => MudDialog.Cancel();
    }
}