# LicenPro WinForms Sample

A small Windows app that shows how to protect your .NET app with [LicenPro](https://www.licenpro.tech).
Run it with your own LicenPro account to try your licenses, then copy the code you need into your app.

![The sample app](docs/app.png)

## Before you start

You need:

1. Windows 10 or 11.
2. [Visual Studio 2022](https://visualstudio.microsoft.com/downloads/) with **.NET desktop development**, or the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).
3. A LicenPro account: [www.licenpro.tech](https://www.licenpro.tech).
4. A product and a license in your account. New here? Follow [first product](https://docs.licenpro.tech/first-product), then [first license](https://docs.licenpro.tech/first-license).

## Setup (once)

### Step 1. Get the code

Press **Code > Download ZIP** on this page and unzip it. Or use Git:

```bash
git clone https://github.com/abdulrahmanMadi/Licenses-Test-Winforms-App.git
```

Open the inner folder `Licenses-Test-Winforms-App`, the one with `Form1.cs`. Steps 2 and 3 happen there.

### Step 2. Add your API key

The app uses this key to talk to LicenPro.

1. In the dashboard, open **Account Settings > API Keys** and press **Generate API Key**. Copy the key.
2. Copy the file `licenpro.settings.example.json` and name the copy `licenpro.settings.json`.
3. Open the copy and replace the text in `ApiKey` with your key:

```json
"LicensingSecrets": {
  "ApiKey": "paste your API key here"
}
```

### Step 3. Add your product's public key

The app uses this key to check that a license is genuine. It is not a secret.

1. In the dashboard, open your product, then **Settings > License signing keys (RSA)**. Copy **Public key (Base64)**.
2. Copy the file `LicenPro.PublicKey.example.txt` and name the copy `LicenPro.PublicKey.txt`.
3. Open the copy and replace the last line, `PASTE_YOUR_PRODUCT_PUBLIC_KEY_HERE`, with your key.

Git ignores both of your files, so your keys stay on your computer.

### Step 4. Run the app

Open `Licenses-Test-Winforms-App.sln` in Visual Studio and press **F5**. Or run this in the inner folder:

```powershell
dotnet run
```

The box **Product Public Key** should say that your key is built into the app.

## Try a license

1. In the dashboard, open your license. Copy the **license key** and press **Download License File**.
2. In the app, press **Browse...** and choose the file you downloaded (`.bin`).
3. Paste the license key.
4. Press **Validate License**.

**VALID** in green means the license works. To try another license of the same product, repeat these four steps.

## What you can try

| Feature | How |
| --- | --- |
| Online validation | Press **Validate License** while connected |
| Start from the saved license | Validate once, then press **Validate from Cache** |
| Renew, suspend or revoke | Change the license in the dashboard, then validate again |
| Device limit | Use the same license on a second computer |
| Features per license | Assign features in the dashboard; they appear under **Assigned Features** |
| End a live session | Validate, then end the session from the dashboard |
| Move to another computer | **Move license to another device...** (Node-Locked licenses) |
| Credits and usage | **Credits & usage...** (Credit-Based and Usage-Based licenses) |
| AI token usage | **AI token usage...** counts the AI tokens your app uses for each license (the answers are simulated) |
| One-click updates | Publish a newer release, then press **Check for updates** |

## If something does not work

| What you see | What to do |
| --- | --- |
| "Your product's public key is missing" | Repeat step 3, then run the app again |
| "Missing API key" | Check that `licenpro.settings.json` exists and that `ApiKey` is inside `LicensingSecrets` |
| "Invalid API key" | Copy the key again, or generate a new one |
| A good license is refused | Check that the public key is from the same product as the license |
| "Maximum number of devices" | Deactivate a device in the dashboard, or raise the device limit |

If Windows hides file extensions, check that your file is not named `LicenPro.PublicKey.txt.txt`.

## Where to look in the code

| File | What it shows |
| --- | --- |
| `Program.cs` | Starting the SDK |
| `Form1.cs` | Validating a license, showing its details, reacting to a lost session |
| `UpdatePromptForm.cs` | Downloading, checking and installing an update |
| `MoveLicenseForm.cs` | Moving a license to another computer |
| `CreditsForm.cs` | Reading the balance and using credits |
| `AiTokenUsageForm.cs` | Reporting the AI tokens your app uses |

Built with .NET 8 and [LicenPro.SDK](https://www.nuget.org/packages/LicenPro.SDK) 1.18.0.

## Learn more

[Quick start](https://docs.licenpro.tech/quick-start) · [WinForms guide](https://docs.licenpro.tech/sdk/winforms) · [Updates](https://docs.licenpro.tech/sdk/auto-updates) · [All docs](https://docs.licenpro.tech)
