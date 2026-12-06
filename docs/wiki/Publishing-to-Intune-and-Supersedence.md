<p align="right"><strong>English</strong> · <a href="Publicacao-no-Intune-e-Substituicao.md">Português (Brasil)</a></p>

# Publishing to Intune, Supersedence & Status

J365 IntunePSApp connects directly to **Microsoft Graph** using least-privilege permissions (`DeviceManagementApps.ReadWrite.All` — never storing passwords or client secrets).

---

## Four Ways to Connect (**Settings › Microsoft Intune**)

1. **Sign in with your account (Delegated + PKCE):** signs in via system browser with MFA and Conditional Access; Intune audit logs record the technician who published each package. Encrypted token cache is bound to your Windows user via DPAPI.
2. **Certificate of this computer (App-Only, Unattended):** generates an RSA-2048 certificate whose private key is sealed inside the **TPM** (Microsoft Platform Crypto Provider, non-exportable) or CNG key store, registering only the public key on the `J365 IntunePSApp` Entra app registration. Ideal for `--batch --publish` automation.
3. **Existing App Registration:** paste a **Connection code** shared by a colleague so multiple technicians share one Entra registration.
4. **Azure Cloud Shell:** generates a ready-to-paste `az ad app` script when a tenant blocks *Microsoft Graph Command Line Tools* during initial registration setup.

---

## Publishing Options & Safeguards

- **Same-Product Detection via Package Mark:** Every published app records `J365 package mark: ...` in its Intune notes. When publishing, J365 IntunePSApp finds existing Intune apps of the **same product even if renamed** (e.g., `"7-Zip 24.08"` vs `"7-Zip"`), preventing two Win32 apps from competing on the same device!
- **When an app already exists (`IfExists`):**
  - **Update existing app:** uploads the new `.intunewin` content version, updates detection, return codes, and metadata, and preserves existing assignments.
  - **Supersede (`Publish_ExistsSupersede`):** creates a **new Win32 app** linked via Microsoft Graph `mobileAppSupersedence` (`Update` in-place or `Replace` uninstall-first). Enables safe **gradual rollout group by group** while keeping the previous version intact for instant rollback (up to 10 apps per Intune supersedence chain).
  - **Create another app** or **Stop without publishing**.
- **Assignments, Exclusion Groups & Delivery Optimization:**
  - Intents: `None` (recommended default), `Available`, `Required`, or `Uninstall` (broad tenant-wide `Required` and `Uninstall` assignments require explicit confirmation).
  - **Exclude Entra group ID:** excludes an Entra ID security group from the assignment.
  - **Saved Entra group presets:** saves friendly group names alongside GUIDs locally.
  - **Delivery Optimization priority:** `Foreground` for urgent security rollouts (`notConfigured` background by default).

---

## Following Rollouts in *Status in Intune*

Click **Status** on any published package card (or in Step 8) to inspect live tenant telemetry:
- Summary cards for **Installed**, **Failed**, **Pending**, **Not installed**, and **Not applicable** — **click any card** or type in the search bar to filter the device table instantly.
- Displays active **Assignments** (including excluded groups) and **Supersedence** chains.
- Translates cryptic hex/MSI/PSADT failure codes (`0x87D1041C`, `0x87D30065`, `0x87D30067`, `1601`, `1603`, `1618`, `1624`, `1625`, `1638`, `1639`, `60001`, `69001`, `69002`, etc.) into plain-language root causes and fixes, with one-click **Export CSV**.
