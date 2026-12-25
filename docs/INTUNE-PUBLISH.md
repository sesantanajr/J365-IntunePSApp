# Publish to Intune

*Português: [abaixo](#publicar-no-intune).*

## Connect with an app certificate (2.4.2, recommended)

*Connect to Intune > Automatic with an app certificate* (from *Settings > Microsoft Intune* too) connects this computer **as the application** instead of a user:

1. An administrator signs in once: **Global Administrator** or **Privileged Role Administrator**, because granting an *application permission* of Microsoft Graph takes one of them. *Microsoft Graph Command Line Tools* asks, besides the two permissions of the setup, for `AppRoleAssignment.ReadWrite.All`, used only to grant the permission below.
2. The registration **J365 IntunePSApp** gets `DeviceManagementApps.ReadWrite.All` also as an **application permission**, with the admin consent (an app role assignment of Microsoft Graph). The delegated permission stays, so technicians can still connect with their own accounts.
3. A **certificate** is created on this computer for your Windows user: RSA 2048, valid for 6, 12 or 24 months (chosen under the option; 12 by default), its key **in the TPM** when the computer has one (otherwise in the Windows key store) and **never exportable**. Only its public part goes to the registration (*Certificates & secrets*, named `J365 IntunePSApp - <computer>`); keys of other tools are sent back unchanged.
4. The application asks Microsoft for a token with a short assertion signed by that key (PS256, as Microsoft recommends) and reads one app from Intune to prove it works. A new key and a new permission take a minute or two to reach every server: the window waits and tries again.

From then on publishing needs **no sign-in, no password and no secret**, and it does not depend on the role, the PIM activation or the Intune license of an account. In Intune and Entra ID the actor is the application *J365 IntunePSApp*.

**Good to know.** The application permission lets the registration manage every app of Intune, so keep track of the computers that hold a certificate. *Settings > Microsoft Intune* shows the certificate (thumbprint, expiry, TPM or key store); *Disconnect* deletes it with its key, and an administrator can remove any key in the Entra admin center (*App registrations > J365 IntunePSApp > Certificates & secrets*) or the application permission (*API permissions*). A month before the expiry the application asks to connect again: the new certificate is added next to the one in use, which keeps working until the new one obtained a token and is then removed from this computer (its public part stays listed until it expires). A connection with an account (the automatic setup with your account, a code) replaces the certificate once it works; the application asks first. With Microsoft Entra Workload ID, Conditional Access for workload identities can also limit where the registration signs in from. The script works the same way by hand: `.\Publish-ToIntune.ps1 -TenantId <tenant> -ClientId <id> -CertificateThumbprint <thumbprint>`.

**When the registration is gone.** If the registration was deleted (or disabled) in Entra ID, the application notices it at start-up and before any browser opens, and *Settings > Microsoft Intune* says *The connection needs attention*: *Connect again* runs the automatic setup, which creates a new registration, and *Disconnect* clears everything saved on this computer (the session, the certificate with its key, the registration) so you can start from the beginning.

## Connect to Intune: every way, every step explained

*Settings > Microsoft Intune > Connect to Intune* (also on the sidebar card, in the publishing dialog and on the card of a generated package) opens a window with three ways in, and Azure Cloud Shell as a link under them:

| Way | When | What happens |
|---|---|---|
| **Automatic with an app certificate** (recommended, 2.4.2) | An administrator who can grant application permissions | See the section above: the application connects by itself afterwards, with no sign-in. |
| **Automatic with my account** (delegated) | You, or someone next to you, has an administrator role | You sign in as an administrator; the registration **J365 IntunePSApp** is created and approved (details below); then you sign in with your own account and the application reads one app from Intune to prove it works. Publishing uses the Intune role of that account. |
| **Use an existing registration** | An administrator already connected the tenant | Paste the **connection code** the administrator copied (*Settings > Microsoft Intune > Copy connection code*, a line like `J365-CONNECT tenant=... client=...`), or type the tenant and the application ID. Each technician then signs in with their own account. |
| **Create it with Azure Cloud Shell** | The automatic setup is blocked in your tenant | The window shows a Bash (or PowerShell) command for [shell.azure.com](https://shell.azure.com). It creates the same registration with the **Azure CLI**, which is already authorised in every tenant, so **no consent screen** appears. Its last line is a connection code: paste it back into the window. |

**Before the automatic setup.** Use an account with one of these roles **active**: Global Administrator, Application Administrator or Cloud Application Administrator (granting the consent for Microsoft Graph may also need a Global Administrator or a Privileged Role Administrator). When the role comes from **Privileged Identity Management**, activate it first (the window has a shortcut to *PIM > My roles*) and wait a minute or two. If your administrator account is not the one you use every day, type it in *Administrator account*: the Microsoft page opens with it.

**What the Microsoft page shows.** *Microsoft Graph Command Line Tools* (Microsoft's own application, the one behind `Connect-MgGraph`) asks for permission to read and write applications and permission grants. Select **Accept**: these permissions are only used to create the registration, and the application keeps nothing of that sign-in.

**When it fails**, the window marks the step that failed and lists the likely causes, each with its action:

| Microsoft's answer | Likely cause | Action in the window |
|---|---|---|
| *The sign-in was cancelled* (`access_denied`, `cancel`) | The consent screen was closed or cancelled | *Try again* and select *Accept* |
| | *"Need admin approval"* appeared: the account has no **active** administrator role | *Activate a role in PIM*, *Try another account* |
| | The page came back without asking anything: the tenant blocks *Microsoft Graph Command Line Tools*, or that app reached its limit of permissions (tenants with many scripts) | *Use Azure Cloud Shell* |
| *No role to create registrations* | The account signed in but may not create applications | *Activate a role in PIM*, *Try another account*, *Use Azure Cloud Shell* |
| AADSTS53003 | Conditional Access blocked the sign-in | Sign in from a compliant device, or ask for an exception |
| AADSTS50105 / AADSTS7000112 | *Microsoft Graph Command Line Tools* is disabled or requires assignment | *Use Azure Cloud Shell* |
| The consent is missing | The administrator created the registration but may not approve Microsoft Graph permissions | *Open consent link* / *Copy link* for a Global Administrator |

*Copy details* puts the step, the code and the message on the clipboard for a ticket. Entra ID > *Sign-in logs* (application *Microsoft Graph Command Line Tools*) shows the exact reason on the Microsoft side.

<p align="center"><img src="screenshots/en/connect-failed.png" alt="A failed setup: the step that failed and the likely causes with their actions" width="62%"> <img src="screenshots/en/connect-shell.png" alt="The Azure Cloud Shell way" width="62%"></p>

## The automatic setup in detail (2.3)

*Connect to Intune > Automatic with my account*:

1. You sign in, in the browser, with an **administrator** of your tenant (Global Administrator; or Application Administrator plus Privileged Role Administrator for the consent). This one sign-in uses **Microsoft Graph Command Line Tools**, Microsoft's own public application (the one behind `Connect-MgGraph`), with the delegated permissions `Application.ReadWrite.All` and `DelegatedPermissionGrant.ReadWrite.All`. Those tokens are used for the setup only and are not kept.
2. The application creates the app registration **J365 IntunePSApp** in your Entra ID: single tenant, public client with the redirect `http://localhost`, **no secret**, and only the delegated permission `DeviceManagementApps.ReadWrite.All`. It creates the enterprise application and grants the **admin consent** for the organisation. Run it again and the same registration is found and repaired, not duplicated.
3. You sign in with the new registration. The **session is remembered**: its refresh token is stored encrypted for your Windows user (DPAPI) in the data folder of the application. *Disconnect* deletes it.

From then on, *Publish to Intune* on the card of a package publishes **inside the application**: no PowerShell window, no new sign-in, with the steps, the percentage and the time left of the upload on screen. When Intune already has a version of the same application ("7-Zip 25.01" for a "7-Zip 26.06" package), the dialog offers to **update that app** (it keeps its assignments) or to create a new one.

Publishing always acts **as the signed-in user**, with that user's own Intune rights. If the administrator who ran the setup cannot grant consent for Microsoft Graph, the registration is still created and the application shows the admin consent link for a Global Administrator.

Prefer to create the registration yourself? The manual steps below still work: type the tenant and the application (client) ID in *Settings > Microsoft Intune > Connect to Intune > Use an existing registration* and sign in.

Every generated package includes `Intune\Publish-ToIntune.ps1`. It creates (or updates) the Windows app (Win32) in your tenant from `intune-app.json` and the `.intunewin` file: name, description, command lines, detection script, requirements, icon and content. By default the app is created **without assignments**, so nothing reaches devices until you assign it.

Since version 2.1.2 the script talks to **Microsoft Graph directly**. No PowerShell module is installed and nothing is stored: you sign in with your own account, in the browser, or (2.4.2) the application signs in by itself with the certificate of this computer (`-CertificateThumbprint`).

> **What was tested.** Publishing has been used against real tenants since 2.4.1: that is how the lookup of earlier versions (fixed in 2.4.2) and the refusals of Intune (now explained) were found. Every step of the script also runs against a local stand-in for Entra ID, Microsoft Graph and Azure Storage that checks what is sent, the cryptographic integrity of the content and, since 2.4.2, the signature of the certificate assertion (also from Windows PowerShell 5.1). The certificate connection itself has not been run against a real tenant by the author yet. Start with `-ValidateOnly`, publish a small package to a test tenant first, and please report results in the issues.

## What you need

1. **Windows PowerShell 5.1** (part of Windows) or PowerShell 7.
2. **An account** allowed to create apps in Intune (for example the *Intune Administrator* role).
3. **Your own app registration** in Microsoft Entra ID. Microsoft retired the shared "Microsoft Intune PowerShell" application, so every tenant uses its own.

### Creating the app registration (once per tenant)

1. [Microsoft Entra admin center](https://entra.microsoft.com) > *Entra ID > App registrations > New registration*.
2. Name: for example `Intune app publishing`. Supported account types: *this organizational directory only*.
3. Redirect URI: platform **Public client/native (mobile & desktop)**, value `http://localhost`. Register.
4. *API permissions > Add a permission > Microsoft Graph > Delegated permissions*: `DeviceManagementApps.ReadWrite.All`. It is the only permission the script asks for.
5. *Grant admin consent*. This takes an **Application Administrator, Cloud Application Administrator or Privileged Role Administrator**; an Intune Administrator alone cannot grant it.
6. Only if you will use the device-code sign-in: *Authentication > Advanced settings > Allow public client flows* = **Yes**.
7. Copy the **Application (client) ID** and the **Directory (tenant) ID** from *Overview*.

No client secret is created: you sign in with your own account and the permission is delegated, so the script can never do more than you can.

## Publishing

**From the application:** *Publish to Intune*, on the result card or in *My packages*, asks what to do when Intune already has the application and for an optional assignment, with its start, deadline and filter ([below](#when-and-for-which-devices-320)). *Validate package* checks everything without connecting. *Publish now* runs inside the application, with the steps, the percentage and the time left; *Run in a PowerShell window* (*Advanced options*) opens the script instead. When it finishes, the result card shows the outcome and an *Open in Intune* link.

Updating several packages at once is on *My packages > Update all*, or `--update-packages` on the command line (3.2.0): each app published before is updated, or superseded, by its ID. A package goes only to the tenant where its app was published: connected to another one, it is generated and not published, with the reason. A new version that could not be published (the network fell, Intune refused it, you cancelled) does not forget which app it updates: publish it from *My packages*, or let the next `--update-packages ... --publish` do it.

**By hand:**

```powershell
cd "<Output>\<App>_<Version>\Intune"

# Checks the files and shows what would be published, without connecting
powershell -ExecutionPolicy Bypass -File .\Publish-ToIntune.ps1 -ValidateOnly

# Publishes (a browser window opens for the sign-in)
powershell -ExecutionPolicy Bypass -File .\Publish-ToIntune.ps1 -TenantId contoso.onmicrosoft.com -ClientId 00000000-0000-0000-0000-000000000000

# Updates the app when one with the same name already exists (assignments are kept)
powershell -ExecutionPolicy Bypass -File .\Publish-ToIntune.ps1 -TenantId contoso.onmicrosoft.com -ClientId <id> -IfExists Update

# Publishes and makes it available to a pilot group
powershell -ExecutionPolicy Bypass -File .\Publish-ToIntune.ps1 -TenantId contoso.onmicrosoft.com -ClientId <id> -AssignIntent available -GroupId <object id of the group>

# A new version as a new app that supersedes the earlier one, required for a pilot group (2.8)
powershell -ExecutionPolicy Bypass -File .\Publish-ToIntune.ps1 -TenantId contoso.onmicrosoft.com -ClientId <id> -IfExists Supersede -AssignIntent required -GroupId <object id of the pilot group>

# Required for the devices of an assignment filter, downloaded now and installed on Saturday night (3.2.0)
powershell -ExecutionPolicy Bypass -File .\Publish-ToIntune.ps1 -TenantId contoso.onmicrosoft.com -ClientId <id> -AssignIntent required -AssignTo AllDevices -FilterId <id of the filter> -DeadlineTime "2027-03-20 22:00"
```

| Parameter | Meaning |
|---|---|
| `-ValidateOnly` | Checks the files and values; nothing is sent. |
| `-DeviceCode` | Signs in with a code instead of the browser. Many organisations block this flow with Conditional Access; prefer the browser. |
| `-IfExists Ask\|Fail\|Update\|Supersede\|CreateNew` | What to do when an app with the same name exists or, when none has it, an app of the same product under another name (the package mark in its notes, packages made since 3.0.6). `Ask` (default) asks in the window; with `-Force` it stops instead. `Update` sends new content and settings to the existing app and keeps its assignments and [what was changed in the admin center](#what-an-update-keeps-320). `Supersede` creates a new app that supersedes the newest of them (see [below](#a-new-version-update-or-supersede-and-follow-the-installation-28)). Since 3.2.0 only an app for the [same devices and the same kind of user](#x64-and-arm64-computer-and-user-320) counts. |
| `-SupersedenceType Update\|Replace` | With `Supersede`, and refused without it (3.2.0): `Update` (default) installs over the earlier version; `Replace` makes Intune uninstall it first. |
| `-AppId <id>` | The app to update, or with `Supersede` the app to supersede, instead of looking it up by name. Refused with `CreateNew` and `Fail`, which would leave it aside (3.2.0). |
| `-AssignIntent none\|available\|required\|uninstall` | Optional assignment, only for an app created by this run. Default `none`. `uninstall` (3.0.8) assigns an uninstall intent. |
| `-AssignTo AllUsers\|AllDevices\|Group` and `-GroupId` | Target of the assignment. Intune has no "available" for all devices. Since 3.2.0 `-GroupId` alone means that group; before, it was left out and the app went to all users. |
| `-ExcludeGroupId <id>` | Optional Entra ID group excluded from the assignment (`exclusionGroupAssignmentTarget`, 3.0.8). |
| `-AvailableTime`, `-DeadlineTime` | Start and deadline of the assignment (3.2.0), as `yyyy-MM-dd HH:mm`. See [below](#when-and-for-which-devices-320). |
| `-UtcTime` | The two times are UTC. Without it, each device reads them on its own clock. |
| `-FilterId <id>` and `-FilterMode include\|exclude` | Assignment filter of Intune (3.2.0): only the devices that match it (`include`, the default) or every device but those (`exclude`). `-FilterMode` alone is refused. |
| `-AutoUpdate` | Who installed the superseded app from the Company Portal gets the new one by itself (3.2.0). Only with `-AssignIntent available` and `-IfExists Supersede`. |
| `-DeliveryOptimizationPriority notConfigured\|foreground` | Delivery Optimization priority on Win32 app assignments (3.0.8). |
| `-EnforceSignatureCheck` | Intune requires a valid Authenticode signature on the detection script (3.0.8) and on the requirement script of a package that only updates (3.2.0). Never turned on by itself: the application offers it only for a signed detection script, and the devices must trust the certificate ([script signing](SIGNING.md#signing-the-scripts-of-your-packages)). |
| `-Force` | Does not ask for confirmation. |
| `-GraphUrl`, `-LoginUrl` | Endpoints of national clouds. |

**What the script does, in order**

1. Reads `intune-app.json`, checks that the files exist, that the `.intunewin` matches the SHA256 recorded when it was generated and that its `Detection.xml` carries the encryption data.
2. Signs in: authorization code with PKCE in your browser, answered on a local port (or a device code).
3. Looks for an app with exactly the same name; when there is none, for an app of the same product under another name (the line `J365 package mark: ...` of its notes, written since 3.0.6). Two apps of one product assigned to the same devices compete for Windows Installer and satisfy each other's detection, so creating another one anyway is said in the output. (Inside the application, the list of earlier versions shows the apps named like the application as a whole word, "Git 2.45" but never "GitHub Desktop"; only an app with exactly this name is preselected. An app of the same name that J365 IntunePSApp did not create is updated only when chosen, and the script says so.) Since 3.2.0 every page of the list of Intune is read, an app for other devices or for another kind of user is named and left as it is, and when the search by product fails nothing is created, instead of leaving a second app of the same product behind.
4. Creates the app, creates a content version, uploads the encrypted content in blocks (four at a time, since 3.2.0 in Windows PowerShell 5.1 too, which the application uses), commits it and waits until Intune confirms it. Throttling and temporary errors are retried, and a line that falls after the upload no longer throws the upload away.
5. If anything fails, or you cancel, after the app was created, **the incomplete app is deleted again**: no empty entry is left in the tenant. What could not be deleted is named. When the line falls before Intune says whether it created the app, the script looks for it (3.2.0), and removes it only when it is the single new app of that name and has no content.
6. With `-IfExists Supersede`, links the new app to the earlier version (supersedence) once its content is active. A refused link leaves the new app published and says why. An app of the same version is updated instead, a newer one is never superseded by an older one, and a chain that already has the 10 apps Intune accepts is told before anything is created (3.2.0).
7. Optionally assigns it, with the excluded group, the start, the deadline and the filter. An updated app keeps its assignments, and the output says when it has none.
8. Writes `publish-result.json` in the same folder: status (`published`, `failed`, `cancelled`), app id, tenant (`tenantId` and, since 3.2.0, its ID in `tenantGuid`), link to the admin center, the supersedence and the assignment (each with `failed: ...` when Intune refused it), or the error. Exit codes: `0` published or validated, `1` failed, `2` cancelled. Since 3.2.0 the file is written as soon as the content is active, before the supersedence and the assignment (`finishing` while they are being made): a window closed in that moment no longer leaves an app in Intune that the package knows nothing about. `unsure` (`created` or `updated`) means that Intune did not answer whether the change was made.

Afterwards: open the link (or the [Intune admin center](https://intune.microsoft.com) > *Apps > Windows*), review the app and assign it to a pilot group before a broad deployment. An app that was updated keeps its assignments, so the new version is already on its way to who has them: the output says which of the two it is.

## A new version: update or supersede, and follow the installation (2.8)

**Update or supersede.** When Intune already has an earlier version of the application:

| | Update the existing app | New app that supersedes it |
|---|---|---|
| What changes | The content and settings of that app, at once | A second app, linked to the earlier one |
| Devices | Every device the app is assigned to gets the new version at its next check-in | Only where the new app is assigned: a pilot group first, then wider |
| Rollback | Publish the earlier package again | The earlier app is still there: unassign the new one |
| Assignments | Kept | The new app starts with the assignment chosen when publishing (or none) |
| Changes made in the admin center | [Kept](#what-an-update-keeps-320) | The new app has what the package says |

### What an update keeps (3.2.0)

An app is also edited in the admin center: a friendlier name, a longer description, one more return code. Before 3.2.0 an update wrote over all of it. Now the script compares the app with what the last publication from this computer asked for. What is different was changed by a person, and it stays:

- **Texts:** name, description, publisher, developer, owner and the two addresses. A name that ends with the number of the earlier version ("7-Zip 24.09") gives way to the one of the package. Lines added to the notes stay below the ones of the application.
- **Requirements:** another minimum Windows, free disk space, ARM64 devices added to an x64 app, and the requirement rules created there.
- **Installation:** the device restart behavior, an installation time above 60 minutes, *Allow available uninstall* turned off, and the return codes added or changed.
- **Signature check** of the detection script, when the script of the new version is signed too.

What the package itself changed goes to the app. The output names each item: `Kept as it is in the Intune admin center: description, return code 1234 (success).` When this computer does not have the earlier package, nobody can tell who wrote a text: the ones of the package go in, and the output lists the ones it replaced (`Replaced by what this package says: ...`). When the settings of the app cannot be read, nothing is changed.

### x64 and ARM64, computer and user (3.2.0)

The same application can be in Intune more than once, for different devices (x64 and ARM64) or for different users (installed for the whole computer, or for each user). They are not versions of each other: updating the x64 app with the ARM64 package would take it away from every x64 device. The script only updates or supersedes an app for the same devices and the same kind of user. The others are named and left as they are, and the new one is created next to them.

The publication window shows those apps after the others, with what they are for (*Replace "7-Zip" (version 26.02), which is for other devices or users: ARM64 · whole computer*). None is ever selected by itself. To replace one on purpose, choose it there, or give its ID with `-AppId`.

### The rules of supersedence

Supersedence follows the rules of Intune ([documentation](https://learn.microsoft.com/intune/app-management/deployment/configure-win32-supersedence)):

- The new app acts only where it is assigned. There, it supersedes the earlier version whether or not the earlier app is assigned too.
- **Update** (default) installs the new version over the earlier one: J365 packages remove earlier versions themselves according to *Versions already installed on the device* (step 5 of the editor, the company defaults and the batch window). **Uninstall first** (`-SupersedenceType Replace`) makes Intune run the uninstall command of the earlier app before, even on devices where it is not assigned. For a package that only updates, keep *Update* (the script says so): with *Uninstall first* the earlier version is gone before the package starts, and a device that is interrupted there has no version left and is no longer offered the new one.
- With an *available* assignment, the Company Portal shows only the new app.
- A chain (A superseded by B, B by C) is superseded by its last app. Intune keeps at most 10 apps in one chain: once no device runs a version any more, unassign and delete it.
- With your account, linking apps takes the Intune permission to relate apps (*Mobile apps > Relate*; Intune Administrator and Application Manager have it). The app certificate uses the application permission `DeviceManagementApps.ReadWrite.All`, which covers it.

The publishing dialog lists the apps of the tenant named like the application and, since 3.0.6, the apps of the same product under another name (same package mark; creating a second app asks first), with *Update* for each one and *New app that supersedes* for the newest earlier version. *Create a new app that supersedes it* (in the dialog, the batch window, or `--if-exists Supersede` on the command line) supersedes the newest app with the same name. When Intune refuses the link, the new app stays published and the result card says why; add the link in the admin center (the new app > *Properties > Supersedence*).

### When, and for which devices (3.2.0)

The publication window, the batch and the command line share these choices of an assignment. All of them are optional, and they only apply to an app created by the publication.

<p align="center"><img src="screenshots/en/publish-assignment.png" alt="The assignment of a publication: excluded group, start, deadline and filter" width="70%"></p>

- **Start.** An available app shows in the Company Portal from then on; a required one is downloaded from then on.
- **Deadline**, for *required* and *uninstall*. Intune downloads the app before and installs it **at that time, not earlier**. Without a deadline, as soon as possible. A deadline that has passed is refused: every device would install at once.
- **The clock.** Each device reads the times on its own clock (22:00 is 22:00 in every branch office), or everyone at the same moment with UTC.
- **Assignment filter.** Narrows the assignment by the properties of the device (model, Windows version, category...). Create it in *Tenant administration > Assignment filters*, open it and paste its address, or only the ID, in the window. The application does not list the filters because that would need a second Microsoft Graph permission.
- **Update by itself who installed the earlier version.** For an *available* app that supersedes another one: Intune installs the new version on the devices whose user got the earlier one from the Company Portal, with the user signed in, within about two check-ins (8 to 16 hours). See [auto-update with supersedence](https://learn.microsoft.com/intune/app-management/deployment/configure-win32-supersedence#use-auto-update-with-app-supersedence).

Only the devices that already have the application: that is a choice of the **package**, not of the assignment (*Install only where the app already exists*, step 5 of the editor). Its requirement script goes with the publication, and Intune shows *Not applicable* on every other device.

**Status in Intune.** *Status in Intune* on the result card of a published package, and *Status* in *My packages*, read with the connection of this computer and the same permission:

- how many devices have the app installed, failed, pending, not installed or not applicable (since 3.0.7, clicking any outcome card filters the device table, alongside live device/user/error search);
- the assignments (groups saved during publishing display their friendly name alongside the object ID) and the supersedence;
- every device, the ones with a problem first, with its error code and what the code usually means (for example `0x87D1041C`: not detected after installing; `0x87D30065` / `0x87D30067`: content download timeout or staging/decryption error; `0x80070642`: the user deferred; `1601` / `1624` / `1625` / `1638` / `1639`: Windows Installer service, transform, policy, version or argument errors; `3010`: restart pending; `60008`/`60012`/`69001`/`69002`: PSAppDeployToolkit and J365 exit codes).

The device install report comes from the report functions of Intune (`retrieveDeviceAppInstallationStatusReport`, or the older `getDeviceInstallStatusReport`, following `@odata.nextLink` across pages), or else from an export of the documented report `DeviceInstallStatusByApp`. A device appears after its next check-in, as in the admin center. *Copy report* gives a tab-separated table and *Export CSV* (3.0.7) writes an RFC 4180 CSV file for Excel or tickets. Nothing is changed in the tenant. The same report as JSON, for a script or a ticket: `J365.IntunePSApp.exe --status <package folder, project.json or app id>` (3.2.0).

## Several applications at once, and apps of the Microsoft Store (2.6, expanded in 3.0.7)

**Batch deploy.** In the catalog, tick several applications (or *Add to batch*, or *Load kit* for a saved `.j365batch.json` file) and choose *Batch package*. One window sets what every package shares (company, owner, silent installation or with notification, existing version handling, force reinstall) and, with *Publish each package to Intune*, what to do with an app of the same name (*update it as a new version*, *create a new app that supersedes it*, *create another*, *do not publish*) and the assignment of the apps it creates (reusing saved Entra ID group presets). *Save kit* saves the selection and shared options to `.j365batch.json`. The tenant and the assignment are confirmed before anything starts. While one package builds, the next installer downloads in the background; each package is published as soon as it is generated, inside the application, with the connection of this computer; a publication that fails is tried again alone, and *Export CSV* saves the batch report. An application that needs a decision (an `.exe` without known silent switches, a name that also matches other applications) is skipped with the reason and opens in the editor. Command line: `J365.IntunePSApp.exe --batch 7zip.7zip,VideoLAN.VLC --mode Silent --publish --assign required --group <group id>` or `J365.IntunePSApp.exe --batch @workstations.j365batch.json`.

**Apps of the Microsoft Store.** The catalog searches the Microsoft Store live (name or product id, for example `9PM860492SZD` for Microsoft PC Manager). These apps are not packaged: they are created in Intune as **Microsoft Store app (new)** (Graph `winGetApp`, which only the beta endpoint of Microsoft Graph has: 2.6 called v1.0 and failed), which Intune installs from the Store and keeps current, with the description of the Store and its official logo. UWP/MSIX apps install in the system context; a Win32 app of the Store that only installs per user, in the user context. An app with the same product id already in Intune is kept, refreshed (texts and logo; its assignments stay) or created again, as chosen. The same connection permission is used (`DeviceManagementApps.ReadWrite.All`). The creation is never sent twice: after a timeout or a 5xx answer the app of the same product id is looked for instead, so a lost answer does not leave a duplicate. The excluded group, the *uninstall* intent, the deadline and the filter of the batch reach these apps too (3.2.0). Intune has no start time and no requirement rule for them: with a start, or with *only where the app already exists*, a Store app is left out with the reason instead of being sent to everyone.

**Notifications and restarts.** Assignments created by the publication follow the type of installation of the package: a silent package hides Intune's toasts (`hideAll`) and one that notifies shows them (`showAll`); a silent package also sets the device restart behavior to *No specific action*. Assignments that already exist in Intune keep their own settings.

## Troubleshooting

| Message | What to check |
|---|---|
| `AADSTS65001` or `AADSTS90094` (consent) | Admin consent was not granted for `DeviceManagementApps.ReadWrite.All`. It takes an Application Administrator, Cloud Application Administrator or Privileged Role Administrator. |
| `AADSTS50011` (redirect URI) | Add the platform *Mobile and desktop applications* with exactly `http://localhost`. |
| `AADSTS7000218` / asks for a client secret | The registration is not a public client: add the platform above; for `-DeviceCode`, also *Allow public client flows* = Yes. |
| `AADSTS700016` / `AADSTS90002` | Wrong application (client) ID or wrong tenant. |
| `AADSTS53003` | Conditional Access blocked the sign-in. With `-DeviceCode`, use the browser sign-in instead. |
| "The sign-in was not completed within 5 minutes" | The browser window was closed. Run the script again. |
| `HTTP 401` (`UnknownError`) from Intune, with any connection | The tenant has **no active Microsoft Intune subscription** (none, only *Basic Mobility and Security*, or a trial that ended): Intune refuses every request then. The setup reads the subscriptions of the tenant and says so; for a connection set up before, use **Check the subscription** (Settings > Microsoft Intune, or the publishing dialog). An administrator activates *Microsoft Intune Plan 1*, or its free trial, in the Microsoft 365 admin center. |
| `HTTP 401` or `HTTP 403` (`Forbidden`) from Intune | Microsoft Graph accepted the sign-in and **Intune** refused it. First, the subscription of the tenant (above). With your account: an Intune role must be **active** now (Intune Administrator or Global Administrator; with PIM, activate it: since 3.2.0 it counts from the next request, without signing in again), your account needs an Intune license unless *Allow access to unlicensed admins* is on (*Intune admin center > Tenant administration > Roles > Administrator licensing*), and the tenant needs an active Intune subscription. The app certificate depends on none of the roles or licenses of an account. The application lists these causes with the error. |
| `AADSTS700027` (certificate) | The public part of the certificate of this computer is not in the registration, or it was added a moment ago: wait a minute, or connect with the certificate again. |
| `AADSTS700024` | The clock of this computer is wrong: correct the date and time of Windows. |
| "An app named ... already exists" | Use `-IfExists Update`, `-IfExists Supersede` or `-IfExists CreateNew`. Intune shows only one of two apps with the same name in the Company Portal. |
| "An app named ... already exists, for other devices or for another kind of user" | The app is the ARM64 or the per-user edition of this one (or the opposite). `-IfExists CreateNew` creates the second app ([x64 and ARM64, computer and user](#x64-and-arm64-computer-and-user-320)). |
| "The apps of Intune could not be listed ... Nothing was created" | The search for an earlier app of the same product failed (network, or Intune busy). Publish again; with `-IfExists CreateNew` the search does not matter. |
| "The settings of the app could not be read, so nothing was changed" | An update reads the app first, to keep what was changed in the admin center. Publish again. |
| "Generated, not published: the earlier package was published in another tenant" | *Update all* never takes a package to a tenant other than its own. Connect to that tenant, or publish it from *My packages*, where you see the tenant and choose. |
| "Intune did not say whether ... was created" (or changed) | The line fell before the answer. Look for the app in the admin center: with no content, delete it; with the new version, there is nothing to do. |
| "The .intunewin file does not match the SHA256" | The file changed after it was generated: generate the package again. |
| "The supersedence chain of ... is full" | Nothing was created. Delete the versions no device runs any more in the admin center, or use `-IfExists Update`. |
| "The app was published, but the assignment failed" | The new app is complete, without the assignment. The message has the answer of Intune: a group or a filter that does not exist, for example. Assign it in the admin center. |
| "The app was published, but the supersedence failed" | The new app is complete, without the link. Intune refuses a chain longer than its limit, or an account without the *Relate* permission: delete the versions no longer installed anywhere, or add the supersedence in the admin center. |
| "Intune did not let this connection read the install report" | The status is in the admin center (the app > *Device install status*). The assignments and the supersedence are still shown. |

---

# Publicar no Intune

## Conectar com certificado do aplicativo (2.4.2, recomendado)

*Conectar ao Intune > Automático com certificado do aplicativo* (também a partir de *Configurações > Microsoft Intune*) conecta este computador **como o aplicativo**, e não como um usuário:

1. Um administrador entra uma vez: **Administrador Global** ou **Administrador de Funções Privilegiadas**, porque conceder uma *permissão de aplicativo* do Microsoft Graph exige uma delas. O *Microsoft Graph Command Line Tools* pede, além das duas permissões da configuração, `AppRoleAssignment.ReadWrite.All`, usada só para conceder a permissão abaixo.
2. O registro **J365 IntunePSApp** recebe `DeviceManagementApps.ReadWrite.All` também como **permissão de aplicativo**, com o consentimento do administrador (uma atribuição de função de aplicativo do Microsoft Graph). A permissão delegada continua, então os técnicos ainda podem conectar com a própria conta.
3. Um **certificado** é criado neste computador para o seu usuário do Windows: RSA 2048, válido por 6, 12 ou 24 meses (escolhidos sob a opção; 12 por padrão), com a chave **no TPM** quando o computador tem um (senão no armazenamento de chaves do Windows) e **nunca exportável**. Só a parte pública vai para o registro (*Certificados e segredos*, com o nome `J365 IntunePSApp - <computador>`); as chaves de outras ferramentas voltam sem alteração.
4. O aplicativo pede o token à Microsoft com uma declaração curta assinada por essa chave (PS256, como a Microsoft recomenda) e lê um app do Intune para provar que funciona. Uma chave e uma permissão novas levam um ou dois minutos para chegar a todos os servidores: a janela aguarda e tenta de novo.

A partir daí a publicação **não pede login, senha nem segredo** e não depende da função, da ativação no PIM nem da licença do Intune de uma conta. No Intune e no Entra ID o autor é o aplicativo *J365 IntunePSApp*.

**Bom saber.** A permissão de aplicativo deixa o registro gerenciar todos os apps do Intune, então acompanhe os computadores que têm um certificado. *Configurações > Microsoft Intune* mostra o certificado (impressão digital, validade, TPM ou armazenamento de chaves); *Desconectar* apaga o certificado e a chave, e um administrador pode remover qualquer chave no centro de administração do Entra (*Registros de aplicativo > J365 IntunePSApp > Certificados e segredos*) ou a permissão de aplicativo (*Permissões de API*). Um mês antes de expirar, o aplicativo pede para conectar de novo: o certificado novo é adicionado ao lado do que está em uso, que continua funcionando até o novo obter um token e só então é removido deste computador (a parte pública dele fica listada até expirar). Uma conexão com conta (a configuração automática com a sua conta, um código) substitui o certificado quando funciona; o aplicativo pergunta antes. Com o Microsoft Entra Workload ID, o Acesso Condicional para identidades de carga de trabalho também pode limitar de onde o registro entra. O script funciona do mesmo jeito manualmente: `.\Publish-ToIntune.ps1 -TenantId <tenant> -ClientId <id> -CertificateThumbprint <impressão digital>`.

**Quando o registro some.** Se o registro foi excluído (ou desativado) no Entra ID, o aplicativo percebe ao abrir e antes de abrir qualquer navegador, e *Configurações > Microsoft Intune* mostra *A conexão precisa de atenção*: *Conectar de novo* executa a configuração automática, que cria um registro novo, e *Desconectar* limpa tudo o que está guardado neste computador (a sessão, o certificado com a chave, o registro) para você começar do zero.

## Conectar ao Intune: os caminhos, cada etapa explicada

*Configurações > Microsoft Intune > Conectar ao Intune* (também no cartão da barra lateral, na janela de publicação e no cartão de um pacote gerado) abre uma janela com três caminhos, e o Azure Cloud Shell como link abaixo deles:

| Caminho | Quando | O que acontece |
|---|---|---|
| **Automático com certificado do aplicativo** (recomendado, 2.4.2) | Um administrador que pode conceder permissões de aplicativo | Veja a seção acima: depois o aplicativo conecta sozinho, sem login. |
| **Automático com a minha conta** (delegada) | Você, ou alguém ao seu lado, tem uma função de administrador | Você entra como administrador; o registro **J365 IntunePSApp** é criado e aprovado (detalhes abaixo); depois você entra com a sua própria conta e o aplicativo lê um app do Intune para provar que funciona. A publicação usa a função do Intune dessa conta. |
| **Usar um registro que já existe** | Um administrador já conectou o tenant | Cole o **código de conexão** que o administrador copiou (*Configurações > Microsoft Intune > Copiar código de conexão*, uma linha como `J365-CONNECT tenant=... client=...`), ou informe o tenant e o ID do aplicativo. Cada técnico então entra com a própria conta. |
| **Criar pelo Azure Cloud Shell** | A configuração automática é bloqueada no seu tenant | A janela mostra um comando Bash (ou PowerShell) para o [shell.azure.com](https://shell.azure.com). Ele cria o mesmo registro com o **Azure CLI**, que já é autorizado em todo tenant, então **nenhuma tela de permissão** aparece. A última linha é um código de conexão: cole-a de volta na janela. |

**Antes da configuração automática.** Use uma conta com uma destas funções **ativas**: Administrador Global, Administrador de Aplicativos ou Administrador de Aplicativos de Nuvem (conceder o consentimento do Microsoft Graph também pode exigir um Administrador Global ou de Função Privilegiada). Se a função vem do **Privileged Identity Management**, ative-a antes (a janela tem um atalho para *PIM > Minhas funções*) e aguarde um ou dois minutos. Se a sua conta administrativa não é a do dia a dia, informe-a em *Conta de administrador*: a página da Microsoft já abre nela.

**O que a página da Microsoft mostra.** O *Microsoft Graph Command Line Tools* (aplicativo da própria Microsoft, o mesmo do `Connect-MgGraph`) pede permissão para ler e gravar aplicativos e concessões de permissão. Clique em **Aceitar**: essas permissões só são usadas para criar o registro, e o aplicativo não guarda nada desse login.

**Quando falha**, a janela marca a etapa que falhou e lista as causas prováveis, cada uma com a sua ação:

| Resposta da Microsoft | Causa provável | Ação na janela |
|---|---|---|
| *O login foi cancelado* (`access_denied`, `cancel`) | A tela de permissão foi fechada ou cancelada | *Tentar novamente* e escolher *Aceitar* |
| | Apareceu *"Aprovação do administrador necessária"*: a conta não tem uma função de administrador **ativa** | *Ativar função no PIM*, *Tentar com outra conta* |
| | A página voltou sem pedir nada: o tenant bloqueia o *Microsoft Graph Command Line Tools*, ou esse aplicativo atingiu o limite de permissões (tenants com muitos scripts) | *Usar o Azure Cloud Shell* |
| *Sem função para criar registros* | A conta entrou, mas não pode criar aplicativos | *Ativar função no PIM*, *Tentar com outra conta*, *Usar o Azure Cloud Shell* |
| AADSTS53003 | O Acesso Condicional bloqueou o login | Entre de um dispositivo em conformidade ou peça uma exceção |
| AADSTS50105 / AADSTS7000112 | O *Microsoft Graph Command Line Tools* está desativado ou exige atribuição | *Usar o Azure Cloud Shell* |
| Falta o consentimento | O administrador criou o registro, mas não pode aprovar permissões do Microsoft Graph | *Abrir link de consentimento* / *Copiar link* para um Administrador Global |

*Copiar detalhes* coloca a etapa, o código e a mensagem na área de transferência para um chamado. Em Entra ID > *Logs de entrada* (aplicativo *Microsoft Graph Command Line Tools*) aparece o motivo exato do lado da Microsoft.

<p align="center"><img src="screenshots/pt-BR/connect-failed.png" alt="Uma configuração que falhou: a etapa e as causas prováveis com as ações" width="62%"> <img src="screenshots/pt-BR/connect-shell.png" alt="O caminho pelo Azure Cloud Shell" width="62%"></p>

## A configuração automática em detalhe (2.3)

*Conectar ao Intune > Automático com a minha conta*:

1. Você entra, no navegador, com um **administrador** do seu tenant (Administrador Global; ou Administrador de Aplicativos mais Administrador de Função Privilegiada para o consentimento). Esse login usa o **Microsoft Graph Command Line Tools**, o aplicativo público da própria Microsoft (o mesmo do `Connect-MgGraph`), com as permissões delegadas `Application.ReadWrite.All` e `DelegatedPermissionGrant.ReadWrite.All`. Esses tokens servem só para a configuração e não são guardados.
2. O aplicativo cria o registro **J365 IntunePSApp** no seu Entra ID: um único tenant, cliente público com o redirecionamento `http://localhost`, **sem segredo** e só com a permissão delegada `DeviceManagementApps.ReadWrite.All`. Cria o aplicativo empresarial e concede o **consentimento do administrador** para a organização. Executando de novo, o mesmo registro é encontrado e corrigido, não duplicado.
3. Você entra com o novo registro. A **sessão fica lembrada**: o refresh token é guardado criptografado para o seu usuário do Windows (DPAPI) na pasta de dados do aplicativo. *Desconectar* o apaga.

Daí em diante, *Publicar no Intune* no cartão de um pacote publica **dentro do aplicativo**: sem janela do PowerShell, sem novo login, com as etapas, a porcentagem e o tempo restante do envio na tela. Quando o Intune já tem uma versão do mesmo aplicativo ("7-Zip 25.01" para um pacote "7-Zip 26.06"), a janela oferece **atualizar esse app** (ele mantém as atribuições) ou criar um novo.

A publicação sempre age **como o usuário conectado**, com os direitos de Intune desse usuário. Se o administrador que executou a configuração não puder conceder consentimento para o Microsoft Graph, o registro é criado mesmo assim e o aplicativo mostra o link de consentimento para um Administrador Global.

Prefere criar o registro você mesmo? Os passos manuais abaixo continuam valendo: informe o tenant e o ID do aplicativo (cliente) em *Configurações > Microsoft Intune > Conectar ao Intune > Usar um registro que já existe* e entre.

Todo pacote gerado inclui o `Intune\Publish-ToIntune.ps1`. Ele cria (ou atualiza) o aplicativo do Windows (Win32) no seu locatário a partir do `intune-app.json` e do arquivo `.intunewin`: nome, descrição, comandos, script de detecção, requisitos, ícone e conteúdo. Por padrão o aplicativo é criado **sem atribuições**, então nada chega aos dispositivos até você atribuir.

Desde a versão 2.1.2 o script fala **direto com o Microsoft Graph**. Nenhum módulo do PowerShell é instalado e nada é guardado: você entra com a sua própria conta, no navegador, ou (2.4.2) o aplicativo entra sozinho com o certificado deste computador (`-CertificateThumbprint`).

> **O que foi testado.** A publicação é usada contra tenants reais desde a 2.4.1: foi assim que apareceram a busca de versões anteriores (corrigida na 2.4.2) e as recusas do Intune (agora explicadas). Todos os passos do script também rodam contra um substituto local do Entra ID, do Microsoft Graph e do Azure Storage que confere o que é enviado, a integridade criptográfica do conteúdo e, desde a 2.4.2, a assinatura da declaração do certificado (também a partir do Windows PowerShell 5.1). A conexão com certificado em si ainda não foi executada pelo autor contra um locatário real. Comece pelo `-ValidateOnly`, publique primeiro um pacote pequeno em um locatário de teste e conte como foi nas issues.

## O que você precisa

1. **Windows PowerShell 5.1** (já vem no Windows) ou PowerShell 7.
2. **Uma conta** com permissão para criar aplicativos no Intune (por exemplo a função *Administrador do Intune*).
3. **Um registro de aplicativo seu** no Microsoft Entra ID. A Microsoft aposentou o aplicativo compartilhado "Microsoft Intune PowerShell", então cada locatário usa o seu.

### Criando o registro de aplicativo (uma vez por locatário)

1. [Centro de administração do Microsoft Entra](https://entra.microsoft.com) > *Entra ID > Registros de aplicativo > Novo registro*.
2. Nome: por exemplo `Publicação de apps no Intune`. Tipos de conta: *somente este diretório organizacional*.
3. URI de redirecionamento: plataforma **Cliente público/nativo (móvel e desktop)**, valor `http://localhost`. Registre.
4. *Permissões de API > Adicionar uma permissão > Microsoft Graph > Permissões delegadas*: `DeviceManagementApps.ReadWrite.All`. É a única permissão que o script pede.
5. *Conceder consentimento do administrador*. Isso exige um **Administrador de Aplicativos, Administrador de Aplicativos de Nuvem ou Administrador de Função com Privilégios**; só a função de Administrador do Intune não consegue conceder.
6. Somente se for usar o login com código de dispositivo: *Autenticação > Configurações avançadas > Permitir fluxos de cliente público* = **Sim**.
7. Copie o **ID do aplicativo (cliente)** e o **ID do diretório (locatário)** em *Visão geral*.

Nenhum segredo de cliente é criado: você entra com a sua própria conta e a permissão é delegada, então o script nunca consegue fazer mais do que você.

## Publicando

**Pelo aplicativo:** *Publicar no Intune*, no cartão de resultado ou em *Meus pacotes*, pergunta o que fazer quando o Intune já tem o aplicativo e pede uma atribuição opcional, com início, prazo e filtro ([abaixo](#quando-e-para-quais-dispositivos-320)). *Validar pacote* confere tudo sem conectar. *Publicar agora* roda dentro do aplicativo, com as etapas, a porcentagem e o tempo restante; *Executar numa janela do PowerShell* (*Opções avançadas*) abre o script. No fim, o cartão de resultado mostra o que aconteceu e um link *Abrir no Intune*.

Atualizar vários pacotes de uma vez fica em *Meus pacotes > Atualizar todos*, ou no `--update-packages` da linha de comando (3.2.0): cada app publicado antes é atualizado, ou substituído, pelo ID dele. Um pacote só vai para o tenant onde o app dele foi publicado: conectado a outro, ele é gerado e não publicado, com o motivo. Uma versão nova que não pôde ser publicada (a rede caiu, o Intune recusou, você cancelou) não esquece qual app ela atualiza: publique-a em *Meus pacotes* ou deixe que o próximo `--update-packages ... --publish` faça isso.

**Manualmente:**

```powershell
cd "<Saída>\<App>_<Versão>\Intune"

# Confere os arquivos e mostra o que seria publicado, sem conectar
powershell -ExecutionPolicy Bypass -File .\Publish-ToIntune.ps1 -ValidateOnly

# Publica (uma janela do navegador abre para o login)
powershell -ExecutionPolicy Bypass -File .\Publish-ToIntune.ps1 -TenantId contoso.onmicrosoft.com -ClientId 00000000-0000-0000-0000-000000000000

# Atualiza o app quando já existe um com o mesmo nome (as atribuições são mantidas)
powershell -ExecutionPolicy Bypass -File .\Publish-ToIntune.ps1 -TenantId contoso.onmicrosoft.com -ClientId <id> -IfExists Update

# Publica e deixa disponível para um grupo piloto
powershell -ExecutionPolicy Bypass -File .\Publish-ToIntune.ps1 -TenantId contoso.onmicrosoft.com -ClientId <id> -AssignIntent available -GroupId <ID do objeto do grupo>

# Uma versão nova como app novo que substitui o anterior, obrigatória para um grupo piloto (2.8)
powershell -ExecutionPolicy Bypass -File .\Publish-ToIntune.ps1 -TenantId contoso.onmicrosoft.com -ClientId <id> -IfExists Supersede -AssignIntent required -GroupId <ID do objeto do grupo piloto>

# Obrigatória para os dispositivos de um filtro de atribuição, baixada agora e instalada no sábado à noite (3.2.0)
powershell -ExecutionPolicy Bypass -File .\Publish-ToIntune.ps1 -TenantId contoso.onmicrosoft.com -ClientId <id> -AssignIntent required -AssignTo AllDevices -FilterId <ID do filtro> -DeadlineTime "2027-03-20 22:00"
```

| Parâmetro | Significado |
|---|---|
| `-ValidateOnly` | Confere os arquivos e valores; nada é enviado. |
| `-DeviceCode` | Entra com um código em vez do navegador. Muitas organizações bloqueiam esse fluxo com Acesso Condicional; prefira o navegador. |
| `-IfExists Ask\|Fail\|Update\|Supersede\|CreateNew` | O que fazer quando já existe um app com o mesmo nome ou, quando nenhum tem esse nome, um app do mesmo produto com outro nome (a marca do pacote nas observações, em pacotes gerados a partir da 3.0.6). `Ask` (padrão) pergunta na janela; com `-Force` ele para. `Update` envia novo conteúdo e configurações para o app existente e mantém as atribuições e [o que foi alterado no centro de administração](#o-que-uma-atualização-mantém-320). `Supersede` cria um app novo que substitui o mais novo deles (veja [abaixo](#uma-versão-nova-atualizar-ou-substituir-e-acompanhar-a-instalação-28)). Desde a 3.2.0, só conta um app para os [mesmos dispositivos e o mesmo tipo de usuário](#x64-e-arm64-computador-e-usuário-320). |
| `-SupersedenceType Update\|Replace` | Com `Supersede`, e recusado sem ele (3.2.0): `Update` (padrão) instala por cima da versão anterior; `Replace` faz o Intune desinstalá-la antes. |
| `-AppId <id>` | O app a atualizar ou, com `Supersede`, o app a substituir, em vez de procurá-lo pelo nome. Recusado com `CreateNew` e `Fail`, que o deixariam de lado (3.2.0). |
| `-AssignIntent none\|available\|required\|uninstall` | Atribuição opcional, só para um app criado nesta execução. Padrão `none`. `uninstall` (3.0.8) atribui intenção de desinstalação. |
| `-AssignTo AllUsers\|AllDevices\|Group` e `-GroupId` | Destino da atribuição. O Intune não tem "disponível" para todos os dispositivos. Desde a 3.2.0, `-GroupId` sozinho já significa esse grupo; antes ele era deixado de lado e o app ia para todos os usuários. |
| `-ExcludeGroupId <id>` | Grupo opcional do Entra ID excluído da atribuição (`exclusionGroupAssignmentTarget`, 3.0.8). |
| `-AvailableTime`, `-DeadlineTime` | Início e prazo da atribuição (3.2.0), como `yyyy-MM-dd HH:mm`. Veja [abaixo](#quando-e-para-quais-dispositivos-320). |
| `-UtcTime` | Os dois horários são UTC. Sem ele, cada dispositivo os lê no próprio relógio. |
| `-FilterId <id>` e `-FilterMode include\|exclude` | Filtro de atribuição do Intune (3.2.0): só os dispositivos que correspondem a ele (`include`, o padrão) ou todos menos eles (`exclude`). `-FilterMode` sozinho é recusado. |
| `-AutoUpdate` | Quem instalou o app substituído pelo Portal da Empresa recebe o novo sozinho (3.2.0). Só com `-AssignIntent available` e `-IfExists Supersede`. |
| `-DeliveryOptimizationPriority notConfigured\|foreground` | Prioridade da Otimização de Entrega nas atribuições Win32 (3.0.8). |
| `-EnforceSignatureCheck` | O Intune exige assinatura Authenticode válida no script de detecção (3.0.8) e no script de requisito de um pacote que apenas atualiza (3.2.0). Nunca é ligado sozinho: o aplicativo só o oferece para um script de detecção assinado, e os dispositivos precisam confiar no certificado ([assinatura de scripts](SIGNING.md#assinar-os-scripts-dos-seus-pacotes)). |
| `-Force` | Não pede confirmação. |
| `-GraphUrl`, `-LoginUrl` | Endereços das nuvens nacionais. |

**O que o script faz, em ordem**

1. Lê o `intune-app.json`, confere se os arquivos existem, se o `.intunewin` bate com o SHA256 registrado quando foi gerado e se o `Detection.xml` dele traz os dados de criptografia.
2. Faz o login: código de autorização com PKCE no seu navegador, respondido em uma porta local (ou código de dispositivo).
3. Procura um app com exatamente o mesmo nome; quando não há, um app do mesmo produto com outro nome (a linha `J365 package mark: ...` das observações, gravada a partir da 3.0.6). Dois apps do mesmo produto atribuídos aos mesmos dispositivos disputam o Windows Installer e um satisfaz a detecção do outro, por isso criar outro mesmo assim é avisado na saída. (Dentro do aplicativo, a lista de versões anteriores mostra os apps com o nome do aplicativo como palavra inteira, "Git 2.45" mas nunca "GitHub Desktop"; só um app com exatamente este nome vem pré-selecionado. Um app do mesmo nome que o J365 IntunePSApp não criou só é atualizado quando escolhido, e o script avisa.) Desde a 3.2.0, todas as páginas da lista do Intune são lidas, um app para outros dispositivos ou para outro tipo de usuário é informado e fica como está, e quando a busca pelo produto falha nada é criado, em vez de deixar para trás um segundo app do mesmo produto.
4. Cria o app, cria uma versão de conteúdo, envia o conteúdo criptografado em blocos (quatro de cada vez, desde a 3.2.0 também no Windows PowerShell 5.1, que o aplicativo usa), confirma e espera o Intune validar. Limite de requisições e erros temporários são repetidos, e uma queda da rede depois do envio não joga mais o envio fora.
5. Se algo falhar, ou se você cancelar, depois de o app ter sido criado, **o app incompleto é apagado**: não fica nenhuma entrada vazia no locatário. O que não pôde ser apagado é informado. Quando a rede cai antes de o Intune dizer se criou o app, o script procura por ele (3.2.0) e só o remove se for o único app novo com aquele nome e estiver sem conteúdo.
6. Com `-IfExists Supersede`, liga o app novo à versão anterior (substituição) assim que o conteúdo dele estiver ativo. Se o Intune recusar a ligação, o app novo continua publicado e o motivo é informado. Um app da mesma versão é atualizado em vez de substituído, um mais novo nunca é substituído por um mais antigo, e uma cadeia que já tem os 10 apps que o Intune aceita é avisada antes de qualquer criação (3.2.0).
7. Opcionalmente atribui, com o grupo excluído, o início, o prazo e o filtro. Um app atualizado mantém as atribuições dele, e a saída avisa quando ele não tem nenhuma.
8. Grava o `publish-result.json` na mesma pasta: situação (`published`, `failed`, `cancelled`), ID do app, tenant (`tenantId` e, desde a 3.2.0, o ID dele em `tenantGuid`), link para o centro de administração, a substituição e a atribuição (cada uma com `failed: ...` quando o Intune a recusou) ou o erro. Códigos de saída: `0` publicado ou validado, `1` falhou, `2` cancelado. Desde a 3.2.0 o arquivo é gravado assim que o conteúdo fica ativo, antes da substituição e da atribuição (`finishing` enquanto elas são feitas): uma janela fechada nesse momento não deixa mais no Intune um app que o pacote desconhece. `unsure` (`created` ou `updated`) quer dizer que o Intune não respondeu se a alteração foi feita.

Depois: abra o link (ou o [centro de administração do Intune](https://intune.microsoft.com) > *Aplicativos > Windows*), revise o aplicativo e atribua a um grupo piloto antes de uma implantação ampla. Um app atualizado mantém as atribuições dele, então a versão nova já está a caminho de quem as tem: a saída diz qual dos dois é o caso.

## Uma versão nova: atualizar ou substituir, e acompanhar a instalação (2.8)

**Atualizar ou substituir.** Quando o Intune já tem uma versão anterior do aplicativo:

| | Atualizar o app existente | App novo que substitui o anterior |
|---|---|---|
| O que muda | O conteúdo e as configurações daquele app, de uma vez | Um segundo app, ligado ao anterior |
| Dispositivos | Todo dispositivo para o qual o app está atribuído recebe a versão nova na próxima sincronização | Só onde o app novo estiver atribuído: primeiro um grupo piloto, depois mais grupos |
| Rollback | Publicar de novo o pacote anterior | O app anterior continua lá: remova a atribuição do novo |
| Atribuições | Mantidas | O app novo começa com a atribuição escolhida ao publicar (ou nenhuma) |
| Alterações feitas no centro de administração | [Mantidas](#o-que-uma-atualização-mantém-320) | O app novo tem o que o pacote diz |

### O que uma atualização mantém (3.2.0)

Um app também é editado no centro de administração: um nome mais amigável, uma descrição maior, mais um código de retorno. Antes da 3.2.0, uma atualização escrevia por cima de tudo isso. Agora o script compara o app com o que a última publicação feita neste computador pediu. O que está diferente foi alterado por uma pessoa e fica:

- **Textos:** nome, descrição, editor, desenvolvedor, proprietário e os dois endereços. Um nome que termina com o número da versão anterior ("7-Zip 24.09") dá lugar ao do pacote. As linhas acrescentadas às observações ficam abaixo das do aplicativo.
- **Requisitos:** outro Windows mínimo, o espaço livre em disco, dispositivos ARM64 acrescentados a um app x64 e as regras de requisito criadas lá.
- **Instalação:** o comportamento de reinicialização, um tempo de instalação acima de 60 minutos, *Permitir desinstalação disponível* desligado e os códigos de retorno acrescentados ou alterados.
- **Verificação da assinatura** do script de detecção, quando o script da versão nova também está assinado.

O que o próprio pacote mudou vai para o app. A saída diz cada item: `Kept as it is in the Intune admin center: description, return code 1234 (success).` Quando este computador não tem o pacote anterior, não dá para saber quem escreveu um texto: entram os do pacote, e a saída lista os que ele trocou (`Replaced by what this package says: ...`). Quando as configurações do app não podem ser lidas, nada é alterado.

### x64 e ARM64, computador e usuário (3.2.0)

O mesmo aplicativo pode estar no Intune mais de uma vez, para dispositivos diferentes (x64 e ARM64) ou para usuários diferentes (instalado para o computador inteiro ou para cada usuário). Um não é versão do outro: atualizar o app x64 com o pacote ARM64 o tiraria de todos os dispositivos x64. O script só atualiza ou substitui um app para os mesmos dispositivos e o mesmo tipo de usuário. Os outros são informados e ficam como estão, e o novo é criado ao lado deles.

A janela de publicação mostra esses apps depois dos demais, dizendo para quem são (*Trocar "7-Zip" (versão 26.02), que é para outros dispositivos ou usuários: ARM64 · todo o computador*). Nenhum vem selecionado. Para trocar um deles de propósito, escolha-o ali ou informe o ID dele em `-AppId`.

### As regras da substituição

A substituição segue as regras do Intune ([documentação](https://learn.microsoft.com/intune/app-management/deployment/configure-win32-supersedence)):

- O app novo só age onde estiver atribuído. Ali, ele substitui a versão anterior, esteja o app anterior atribuído ou não.
- **Atualizar** (padrão) instala a versão nova por cima da anterior: os pacotes do J365 removem as versões anteriores sozinhos conforme *Versões já instaladas no dispositivo* (etapa 5 do editor, padrões da empresa e janela de lote). **Desinstalar antes** (`-SupersedenceType Replace`) faz o Intune executar antes o comando de desinstalação do app anterior, mesmo nos dispositivos onde ele não está atribuído. Em um pacote que apenas atualiza, mantenha *Atualizar* (o script avisa): com *Desinstalar antes*, a versão anterior sai antes de o pacote começar, e um dispositivo interrompido nesse ponto fica sem nenhuma versão e deixa de receber a oferta da nova.
- Com uma atribuição *disponível*, o Portal da Empresa mostra só o app novo.
- Uma cadeia (A substituído por B, B por C) é substituída pelo último app dela. O Intune aceita no máximo 10 apps numa cadeia: quando nenhum dispositivo usar mais uma versão, remova as atribuições dela e exclua-a.
- Com a sua conta, ligar apps exige a permissão do Intune de relacionar apps (*Aplicativos móveis > Relacionar*; Administrador do Intune e Gerenciador de Aplicativos têm). O certificado do aplicativo usa a permissão de aplicativo `DeviceManagementApps.ReadWrite.All`, que cobre isso.

A janela de publicação lista os apps do tenant com o nome do aplicativo e, a partir da 3.0.6, os apps do mesmo produto com outro nome (mesma marca do pacote; criar um segundo app pede confirmação), com *Atualizar* para cada um e *App novo que substitui* para a versão anterior mais nova. *Criar um app novo que substitui o existente* (na janela, no lote ou com `--if-exists Supersede` na linha de comando) substitui o app mais novo com o mesmo nome. Se o Intune recusar a ligação, o app novo continua publicado e o cartão de resultado diz o motivo; adicione a ligação no centro de administração (o app novo > *Propriedades > Substituição*).

### Quando, e para quais dispositivos (3.2.0)

A janela de publicação, o lote e a linha de comando têm as mesmas opções de atribuição. Todas são opcionais e só valem para um app criado pela publicação.

<p align="center"><img src="screenshots/pt-BR/publish-assignment.png" alt="A atribuição de uma publicação: grupo excluído, início, prazo e filtro" width="70%"></p>

- **Início.** Um app disponível aparece no Portal da Empresa a partir dele; um obrigatório é baixado a partir dele.
- **Prazo**, para *obrigatório* e *desinstalar*. O Intune baixa o app antes e instala **nessa hora, não antes**. Sem prazo, assim que possível. Um prazo que já passou é recusado: todos os dispositivos instalariam na hora.
- **O relógio.** Cada dispositivo lê os horários no próprio relógio (22:00 é 22:00 em cada filial), ou todos no mesmo momento, com UTC.
- **Filtro de atribuição.** Restringe a atribuição por propriedades do dispositivo (modelo, versão do Windows, categoria...). Crie-o em *Administração de locatários > Filtros de atribuição*, abra-o e cole o endereço, ou só o ID, na janela. O aplicativo não lista os filtros porque isso exigiria uma segunda permissão do Microsoft Graph.
- **Atualizar sozinho quem instalou a versão anterior.** Para um app *disponível* que substitui outro: o Intune instala a versão nova nos dispositivos cujo usuário obteve a anterior pelo Portal da Empresa, com o usuário conectado, em até duas sincronizações (8 a 16 horas). Veja a [atualização automática com substituição](https://learn.microsoft.com/intune/app-management/deployment/configure-win32-supersedence#use-auto-update-with-app-supersedence).

Só os dispositivos que já têm o aplicativo: essa é uma escolha do **pacote**, não da atribuição (*Instalar só onde o app já existe*, etapa 5 do editor). O script de requisito dele vai junto na publicação, e o Intune mostra *Não aplicável* em todos os outros dispositivos.

**Status no Intune.** *Status no Intune*, no cartão de resultado de um pacote publicado, e *Status*, em *Meus pacotes*, leem com a conexão deste computador e a mesma permissão:

- quantos dispositivos têm o app instalado, com falha, pendente, não instalado ou não aplicável (a partir da 3.0.7, clicar em qualquer cartão de resumo filtra os dispositivos, além da busca por dispositivo, usuário ou erro);
- as atribuições (grupos salvos durante a publicação exibem o nome amigável junto ao ID do objeto) e a substituição;
- cada dispositivo, os com problema primeiro, com o código do erro e o que ele costuma significar (por exemplo `0x87D1041C`: não detectado depois de instalar; `0x87D30065` / `0x87D30067`: tempo esgotado ou falha ao preparar/descriptografar o conteúdo; `0x80070642`: o usuário adiou; `1601` / `1624` / `1625` / `1638` / `1639`: serviço, transformação `.mst`, política, versão ou argumento do Windows Installer; `3010`: reinicialização pendente; `60008`/`60012`/`69001`/`69002`: códigos do PSAppDeployToolkit e do J365).

O relatório de instalação por dispositivo vem das funções de relatório do Intune (`retrieveDeviceAppInstallationStatusReport`, ou a antiga `getDeviceInstallStatusReport`, seguindo `@odata.nextLink` entre páginas) ou, se nenhuma responder, de uma exportação do relatório documentado `DeviceInstallStatusByApp`. Um dispositivo aparece depois da próxima sincronização, como no centro de administração. *Copiar relatório* gera uma tabela separada por tabulações e *Exportar CSV* (3.0.7) grava um arquivo CSV para Excel ou chamados. Nada é alterado no tenant. O mesmo relatório em JSON, para um script ou um chamado: `J365.IntunePSApp.exe --status <pasta do pacote, project.json ou ID do app>` (3.2.0).

## Vários aplicativos de uma vez e apps da Microsoft Store (2.6, ampliado na 3.0.7)

**Deploy em lote.** No catálogo, marque vários aplicativos (ou *Adicionar ao lote*, ou *Carregar kit* para abrir um arquivo `.j365batch.json`) e escolha *Gerar em lote*. Uma janela define o que todos os pacotes compartilham (empresa, proprietário, instalação silenciosa ou com notificação, versões já instaladas e reinstalação forçada) e, com *Publicar cada pacote no Intune*, o que fazer com um app de mesmo nome (*atualizar como nova versão*, *criar app novo que substitui*, *criar outro*, *não publicar*) e a atribuição dos apps criados (reaproveitando grupos salvos do Entra ID). *Salvar kit* grava a seleção e as opções em `.j365batch.json`. O tenant e a atribuição são confirmados antes de começar. Enquanto um pacote gera, o próximo instalador é baixado em segundo plano; cada pacote é publicado assim que é gerado, dentro do aplicativo, com a conexão deste computador; uma publicação que falha é tentada de novo sozinha, e *Exportar CSV* salva o relatório do lote. Um aplicativo que precisa de decisão (um `.exe` sem parâmetros silenciosos conhecidos, um nome que também corresponde a outros aplicativos) é pulado com o motivo e abre no editor. Linha de comando: `J365.IntunePSApp.exe --batch 7zip.7zip,VideoLAN.VLC --mode Silent --publish --assign required --group <id do grupo>` ou `J365.IntunePSApp.exe --batch @estacoes.j365batch.json`.

**Apps da Microsoft Store.** O catálogo pesquisa a Microsoft Store ao vivo (nome ou ID do produto, por exemplo `9PM860492SZD` para o Microsoft PC Manager). Esses apps não são empacotados: são criados no Intune como **Aplicativo da Microsoft Store (novo)** (Graph `winGetApp`, que só existe no endpoint beta do Microsoft Graph: a 2.6 chamava o v1.0 e falhava), que o Intune instala pela Store e mantém atualizado, com a descrição da Store e o logo oficial. Apps UWP/MSIX instalam no contexto do sistema; um app Win32 da Store que só instala por usuário, no contexto do usuário. Um app com o mesmo ID já existente no Intune é mantido, atualizado (textos e logo; as atribuições ficam) ou criado de novo, conforme a escolha. A permissão da conexão é a mesma (`DeviceManagementApps.ReadWrite.All`). A criação nunca é enviada duas vezes: depois de um timeout ou de uma resposta 5xx, o app do mesmo ID é procurado, então uma resposta perdida não deixa duplicata. O grupo excluído, a intenção *desinstalar*, o prazo e o filtro do lote chegam também a esses apps (3.2.0). O Intune não tem horário de início nem regra de requisito para eles: com um início, ou com *só onde o app já existe*, um app da Store fica de fora, com o motivo, em vez de ser enviado a todos.

**Notificações e reinicialização.** As atribuições criadas pela publicação seguem o tipo de instalação do pacote: um pacote silencioso oculta as notificações do Intune (`hideAll`) e um com notificação mostra todas (`showAll`); um pacote silencioso também define o comportamento de reinicialização como *Nenhuma ação específica*. Atribuições que já existem no Intune mantêm a configuração delas.

## Solução de problemas

| Mensagem | O que conferir |
|---|---|
| `AADSTS65001` ou `AADSTS90094` (consentimento) | O consentimento do administrador não foi concedido para `DeviceManagementApps.ReadWrite.All`. Exige Administrador de Aplicativos, Administrador de Aplicativos de Nuvem ou Administrador de Função com Privilégios. |
| `AADSTS50011` (URI de redirecionamento) | Adicione a plataforma *Aplicativos móveis e de desktop* com exatamente `http://localhost`. |
| `AADSTS7000218` / pede um segredo de cliente | O registro não é cliente público: adicione a plataforma acima; para `-DeviceCode`, também *Permitir fluxos de cliente público* = Sim. |
| `AADSTS700016` / `AADSTS90002` | ID do aplicativo (cliente) errado ou locatário errado. |
| `AADSTS53003` | O Acesso Condicional bloqueou o login. Com `-DeviceCode`, use o login pelo navegador. |
| "The sign-in was not completed within 5 minutes" | A janela do navegador foi fechada. Execute o script de novo. |
| `HTTP 401` (`UnknownError`) do Intune, com qualquer conexão | O tenant **não tem uma assinatura ativa do Microsoft Intune** (nenhuma, só a *Mobilidade e Segurança Básicas*, ou uma avaliação que terminou): aí o Intune recusa qualquer pedido. A configuração lê as assinaturas do tenant e avisa; para uma conexão configurada antes, use **Verificar a assinatura** (Configurações > Microsoft Intune, ou a janela de publicação). Um administrador ativa o *Microsoft Intune Plan 1*, ou a avaliação gratuita, no Centro de administração do Microsoft 365. |
| `HTTP 401` ou `HTTP 403` (`Forbidden`) do Intune | O Microsoft Graph aceitou o login e o **Intune** recusou. Primeiro, a assinatura do tenant (acima). Com a sua conta: uma função do Intune precisa estar **ativa** agora (Administrador do Intune ou Administrador Global; com PIM, ative-a: desde a 3.2.0 ela vale a partir do próximo pedido, sem novo login), a sua conta precisa de licença do Intune a menos que *Permitir acesso a administradores sem licença* esteja ligado (*centro de administração do Intune > Administração de locatários > Funções > Licenciamento de administrador*), e o tenant precisa de uma assinatura ativa do Intune. O certificado do aplicativo não depende de função nem de licença de uma conta. O aplicativo lista essas causas junto com o erro. |
| `AADSTS700027` (certificado) | A parte pública do certificado deste computador não está no registro, ou foi adicionada agora: aguarde um minuto, ou refaça a conexão com certificado. |
| `AADSTS700024` | O relógio deste computador está errado: corrija a data e a hora do Windows. |
| "An app named ... already exists" | Use `-IfExists Update`, `-IfExists Supersede` ou `-IfExists CreateNew`. O Intune mostra só um de dois apps com o mesmo nome no Portal da Empresa. |
| "An app named ... already exists, for other devices or for another kind of user" | O app é a edição ARM64 ou por usuário deste (ou o contrário). `-IfExists CreateNew` cria o segundo app ([x64 e ARM64, computador e usuário](#x64-e-arm64-computador-e-usuário-320)). |
| "The apps of Intune could not be listed ... Nothing was created" | A busca por um app anterior do mesmo produto falhou (rede, ou Intune ocupado). Publique de novo; com `-IfExists CreateNew` essa busca não importa. |
| "The settings of the app could not be read, so nothing was changed" | Uma atualização lê o app antes, para manter o que foi alterado no centro de administração. Publique de novo. |
| "Gerado, não publicado: o pacote anterior foi publicado em outro tenant" | *Atualizar todos* nunca leva um pacote para um tenant que não seja o dele. Conecte-se àquele tenant ou publique por *Meus pacotes*, onde você vê o tenant e escolhe. |
| "O Intune não disse se ... foi criado" (ou alterado) | A rede caiu antes da resposta. Procure o app no centro de administração: sem conteúdo, exclua-o; com a versão nova, não há nada a fazer. |
| "The .intunewin file does not match the SHA256" | O arquivo mudou depois de gerado: gere o pacote novamente. |
| "The supersedence chain of ... is full" | Nada foi criado. Exclua no centro de administração as versões que nenhum dispositivo usa mais, ou use `-IfExists Update`. |
| "The app was published, but the assignment failed" | O app novo está completo, sem a atribuição. A mensagem traz a resposta do Intune: um grupo ou um filtro que não existe, por exemplo. Atribua-o no centro de administração. |
| "The app was published, but the supersedence failed" | O app novo está completo, sem a ligação. O Intune recusa uma cadeia maior que o limite dele, ou uma conta sem a permissão *Relacionar*: exclua as versões que não estão mais instaladas em lugar nenhum, ou adicione a substituição no centro de administração. |
| "O Intune não deixou esta conexão ler o relatório de instalação" | O status está no centro de administração (o app > *Status de instalação do dispositivo*). As atribuições e a substituição continuam aparecendo. |
