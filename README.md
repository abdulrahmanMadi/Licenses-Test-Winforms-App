# LicenPro WinForms Sample

A Windows app for testing your LicenPro licenses. You create the product and the license on the
[LicenPro website](https://www.licenpro.tech) first, then test the license here.

![The sample app](docs/app.png)

## 1. On the LicenPro website

1. Sign in and create a **product**.
2. Create a **license** for it. Copy the **license key** and press **Download License File** (`.bin`).
3. In the product, open **Settings > License signing keys (RSA)** and copy **Public key (Base64)**.
4. Open **Account Settings > API Keys**, press **Generate API Key** and copy the key.

## 2. In this project (once)

Download the code (**Code > Download ZIP**) and open the inner folder `Licenses-Test-Winforms-App`.

| Copy this file | Name the copy | Put in it |
| --- | --- | --- |
| `licenpro.settings.example.json` | `licenpro.settings.json` | Your API key, in `ApiKey` |
| `LicenPro.PublicKey.example.txt` | `LicenPro.PublicKey.txt` | Your public key, in place of the last line |

Then open `Licenses-Test-Winforms-App.sln` in Visual Studio 2022 and press **F5**.

## 3. Test the license

1. Press **Browse...** and choose the license file (`.bin`).
2. Paste the license key.
3. Press **Validate License**. **VALID** in green means it works.

Change the license on the website (renew, suspend, revoke, device limit), then validate again to see the result here.
You can also test moving a license to another computer, credits, AI token usage and app updates.

## If something does not work

| Message | Fix |
| --- | --- |
| Public key is missing | Check `LicenPro.PublicKey.txt`, then run the app again |
| Missing or invalid API key | Check `ApiKey` in `licenpro.settings.json` |
| A good license is refused | Use the public key of the same product |

Built with .NET 8 and [LicenPro.SDK](https://www.nuget.org/packages/LicenPro.SDK). Help: [docs.licenpro.tech](https://docs.licenpro.tech)
