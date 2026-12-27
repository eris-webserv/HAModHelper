using UnityEngine;
using UnityEngine.UI;
using UniverseLib.UI;
using UniverseLib.UI.Models;

namespace HAModHelper.GamePlugin.Menu.Systems;

internal sealed partial class MenuWindow
{
    FriendLogin? pendingLogin;
    InputFieldRef? passwordField;

    InputFieldRef Field(GameObject parent, string name, string hint, int x, int y, int width)
    {
        var field = UIFactory.CreateInputField(parent, name, hint);
        Place(field.GameObject, x, y, width, 52);
        field.Component.textComponent.font = field.PlaceholderText.font = font;
        field.Component.textComponent.fontSize = field.PlaceholderText.fontSize = 20;
        field.Component.textComponent.supportRichText = false;
        return field;
    }

    void Account()
    {
        if (dialog != null || PlayerData.Instance == null) return;
        var saved = FriendLogin.Read();
        var draft = pendingLogin ?? saved;
        navigation.SetActive(false);
        dialog = Box(frame, "Account", 0, 0, 980, 672, Color.clear);
        Label(dialog, "Account", 260, 10, 460, 65, 36).alignment = TextAnchor.MiddleCenter;
        Label(dialog, "Username", 76, 158, 820, 38, 23);
        var name = Field(dialog, "Username", "Username", 76, 202, 828);
        name.Component.characterLimit = 15;
        name.Text = draft.Username;
        Label(dialog, "Password (rand_code)", 76, 274, 820, 38, 23);
        var code = Field(dialog, "Code", "Existing rand_code", 76, 318, 652);
        passwordField = code;
        code.Component.inputType = InputField.InputType.Password;
        code.Component.asteriskChar = '*';
        code.Text = draft.Code;
        ButtonRef show = null!;
        show = Button(dialog, "Show", 746, 318, 158, 52, Accent, ToggleVisibility);
        void ToggleVisibility()
        {
            bool reveal = code.Component.inputType == InputField.InputType.Password;
            code.Component.inputType = reveal ? InputField.InputType.Standard : InputField.InputType.Password;
            code.Component.ForceLabelUpdate();
            show.ButtonText.text = reveal ? "HIDE" : "SHOW";
        }

        var error = Label(dialog, "", 76, 382, 828, 46, 20, new Color(1, .45f, .38f));
        Button(dialog, "Cancel", 26, 600, 190, 54, Ink, Cancel);
        Button(dialog, "Apply", 744, 600, 210, 54, green, () =>
        {
            string user = name.Text.Trim();
            string token = code.Text.Trim();
            if (user.Equals(saved.Username, StringComparison.OrdinalIgnoreCase) && token == saved.Code)
                pendingLogin = null;
            else if (user.Length is < 4 or > 15 || user.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('_' or '-' or '.')))
            {
                error.text = "Use 4-15 letters, numbers, dots, underscores or hyphens.";
                return;
            }
            else if (token.Length is < 1 or > 128 || token.Any(c => char.IsControl(c) || char.IsWhiteSpace(c)))
            {
                error.text = "Enter the existing rand_code for this account.";
                return;
            }
            else
            {
                bool same = user.Equals(saved.Username, StringComparison.OrdinalIgnoreCase);
                pendingLogin = new FriendLogin(user.ToLowerInvariant(), same ? saved.Display : user, token);
            }
            Cancel();
            UpdateFooter();
        });
        Label(dialog, "Don't send your rand_code to anyone you don't trust, or they might be able to impersonate you.",
            76, 472, 828, 92, 22, new Color(1, .79f, .41f));
    }

    sealed class FriendLogin(string username, string display, string code)
    {
        internal readonly string Username = username, Display = display, Code = code;

        internal static FriendLogin Read()
        {
            var data = PlayerData.Instance;
            return new(data.GetGlobalString("username_lower"), data.GetGlobalString("username_punctuated"),
                data.GetGlobalString("rand_code"));
        }

        internal void Write()
        {
            var globals = PlayerData.Instance.global_vals;
            var file = globals.GetFile("general");
            file.SetString("username_lower", Username, "default", false);
            file.SetString("username_punctuated", Display, "default", false);
            file.SetString("rand_code", Code, "default", false);
            globals.InstantlySaveAll();
        }
    }
}
