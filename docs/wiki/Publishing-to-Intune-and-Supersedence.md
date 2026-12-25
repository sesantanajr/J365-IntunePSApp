<p align="center">
  <strong>🇺🇸 English</strong> · <a href="Publicacao-no-Intune-e-Substituicao.md">🇧🇷 Português (Brasil)</a>
</p>

> [Wiki Home](Home.md) › **Chapter 8: Publishing to Intune & Supersedence**

# 8. Publishing to Intune & Supersedence

<table><tr><td width="50%"><b>4 Entra ID Connection Modes</b><br><img src="https://raw.githubusercontent.com/sesantanajr/J365-IntunePSApp/main/docs/screenshots/en/connection.png" alt="Entra ID connection options" width="100%"></td><td width="50%"><b>Publish &amp; Assignment Options</b><br><img src="https://raw.githubusercontent.com/sesantanajr/J365-IntunePSApp/main/docs/screenshots/en/publish.png" alt="Publish dialog" width="100%"></td></tr><tr><td width="50%"><b>Phased Rollout via Supersedence</b><br><img src="https://raw.githubusercontent.com/sesantanajr/J365-IntunePSApp/main/docs/screenshots/en/publish-supersede.png" alt="Supersedence options" width="100%"></td><td width="50%"><b>Live Device Install Status</b><br><img src="https://raw.githubusercontent.com/sesantanajr/J365-IntunePSApp/main/docs/screenshots/en/status.png" alt="Status in Intune" width="100%"></td></tr></table>

> [!IMPORTANT]
> **Zero Client Secrets:** Unattended Graph authentication stores an RSA-2048 private key inside your Windows **TPM** (`Microsoft Platform Crypto Provider`) and signs short-lived PS256 JWT assertions — no client secret ever touches disk.

---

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
  - **Update existing app:** uploads the new `.intunewin` content version, updates detection, return codes, and metadata, and preserves the assignments and what was changed in the admin center ([below](#what-an-update-keeps-320)).
  - **Supersede (`Supersede`):** creates a **new Win32 app** linked via Microsoft Graph `mobileAppSupersedence` (`Update` in-place or `Replace` uninstall-first). Enables safe **gradual rollout group by group** while keeping the previous version intact for instant rollback (up to 10 apps per Intune supersedence chain: since 3.2.0 a full chain is told before anything is created). For a package that only updates, keep `Update`: with `Replace` the earlier version is gone before the package starts, and a device that is interrupted there is no longer offered the new one.
  - **Create another app** or **Stop without publishing**.
  - *(3.2.0)* The versions are compared before anything changes: the same version published again updates its app instead of adding another, and a package **older** than the app in Intune is never put over it without a question. An updated app keeps its assignments, and when it has none the result says that nobody gets it.
- **Assignments, Exclusion Groups & Delivery Optimization:**
  - Intents: `None` (recommended default), `Available`, `Required`, or `Uninstall` (broad tenant-wide `Required` and `Uninstall` assignments require explicit confirmation).
  - **Exclude Entra group ID:** excludes an Entra ID security group from the assignment. It must hold the same kind of member as the assignment (users or devices): Intune ignores the exclusion of a device group from an assignment to users, and the reverse.
  - **Saved Entra group presets:** saves friendly group names alongside GUIDs locally.
  - **Delivery Optimization priority:** `Foreground` for urgent security rollouts (`notConfigured` background by default).

---

## When, and for Which Devices (New in 3.2.0)

<p align="center"><img src="https://raw.githubusercontent.com/sesantanajr/J365-IntunePSApp/main/docs/screenshots/en/publish-assignment.png" alt="Assignment with start, deadline, filter and automatic update" width="100%"></p>

| Field | Command line | What Intune does |
| --- | --- | --- |
| **Start** | `--available-time "2027-03-15 08:00"` | An available app shows in the Company Portal from then on; a required one is downloaded from then on. Empty: at once. |
| **Deadline** | `--deadline "2027-03-20 22:00"` | A required app is downloaded before and installed at that time, not earlier (removed, in an *uninstall* assignment). An available app has no deadline. |
| **These times are UTC** | `--utc` | Off, each device reads the time on its own clock: 22:00 is 22:00 in every branch office. |
| **Assignment filter** | `--filter <id>`, `--filter-mode include\|exclude` | Only the devices that match the filter get the app, or every device but those. |
| **Update by itself who installed the earlier version from the Company Portal** | `--auto-update` | The user does not have to ask again: with the user signed in, Intune installs the new version within about two check-ins (8 to 16 hours). Only for an *available* app that supersedes another. |

- **Finding the filter:** in the Intune admin center, open **Tenant administration › Assignment filters** and the filter, and paste the address of the page or the ID. The same works for the address of a group. The application does not list the filters, because reading them would take one more permission in your tenant.
- **What is refused before the sign-in:** a deadline that has passed or comes before the start, a deadline for an available app, and the automatic update without supersedence.
- **Microsoft Store apps** take the deadline and the filter. Intune has no start time for them, so an app with a start time is left out and told, instead of reaching everyone at once.

---

## What an Update Keeps (3.2.0)

An update used to write over what someone had changed in the Intune admin center. Now the publication compares the app with what the last one from this computer asked for, and keeps what a person changed since:

| Kept | When |
| --- | --- |
| Name, description, publisher, developer, owner, addresses | They differ from what was published. A name that ends with the number of the earlier version gives way to the one of the package. |
| Lines added to the notes | Always, below the ones of the application. |
| Minimum Windows, device restart, installation time, free disk space, *Allow available uninstall* | The package does not ask for a new value of its own. |
| Return codes, requirement rules, ARM64 devices added to an x64 app | They were added or changed there. |
| Signature check of the detection script | The script of the new version is signed too. |

The output names each one: `Kept as it is in the Intune admin center: description, return code 1234 (success).` What the package itself changed goes to the app. Without the earlier package on this computer, nobody can tell who wrote a text: the ones of the package go in, and the output lists what they replaced.

---

## One Application, Several Apps: x64 and ARM64, Computer and User (3.2.0)

The x64 and the ARM64 edition of an application, or the one for the whole computer and the one for each user, are not versions of each other. Updating one with the package of the other would take the application away from the devices of the first.

- Only an app for the **same devices and the same kind of user** is an earlier version. The others are named and left as they are, and the new app is created next to them.
- The publication window lists them last, with what they are for: *Replace "7-Zip" (version 26.02), which is for other devices or users: ARM64 · whole computer*. None is ever selected by itself.
- To replace one on purpose, choose it in the window, or run the script of the package with `-AppId <id>`.

---

## A Publication That Survives the Network (3.2.0)

- A line that falls after the upload does not throw the upload away: the renewal of the sign-in, the change of the app, its supersedence and its assignment are asked again, and what may have been done is checked in Intune first.
- **Cancelling** removes the app that was created, even when Intune asks to wait, and names whatever could not be removed. In the last steps, with the new version already in Intune, the supersedence and the assignment are finished instead of being left halfway.
- The result is saved as soon as the content is active: closing the window at that moment no longer leaves an app in Intune that the package does not know about.
- When Intune does not say whether the app was created or changed, the result says exactly that, and what to look at.
- The result tells apart *published*, *published without the assignment* and *published without the supersedence*, with the reason and what to do.
- A role activated with **Privileged Identity Management** after the sign-in counts from the next request: there is no need to sign in again.
- Large packages travel four blocks at a time, in Windows PowerShell 5.1 too, and those of more than 2 GB arrive whole (earlier versions stopped after the first block).

---

## Following Rollouts in *Status in Intune*

Click **Status** on any published package card (or in Step 8) to inspect live tenant telemetry:
- Summary cards for **Installed**, **Failed**, **Pending**, **Not installed**, and **Not applicable** — **click any card** or type in the search bar to filter the device table instantly.
- Displays active **Assignments** (including excluded groups and, since 3.2.0, the filter, the start, the deadline with its clock, and the automatic update) and **Supersedence** chains.
- Translates cryptic hex/MSI/PSADT failure codes (`0x87D1041C`, `0x87D30065`, `0x87D30067`, `1601`, `1603`, `1618`, `1624`, `1625`, `1638`, `1639`, `60001`, `69001`, `69002`, etc.) into plain-language root causes and fixes, with one-click **Export CSV**.
- *(3.2.0)* The same on the command line, as JSON: `J365.IntunePSApp.exe --status <package folder|project.json|app id> | Out-Host` shows the assignments, the supersedence, the count of devices and each failure with what its code means.

---

| Previous | Home | Next |
| :--- | :---: | ---: |
| [← 7. Batch Packaging & Reusable Kits](Batch-Packaging-and-Kits.md) | [Wiki Home](Home.md) | [9. Script Signing & App Control →](Script-Signing-and-App-Control.md) |
