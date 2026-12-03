# offlags

Windows utility for network diagnostics and DNS profile switching.

## Easiest way to build with GitHub Desktop (no PowerShell commands)

### 1. Install GitHub Desktop

Download and install GitHub Desktop for Windows:
https://desktop.github.com/

Open it and sign in to the GitHub account where you want the `offlags` repository to live.

### 2. Extract this project

Extract the downloaded `offlags` folder somewhere easy to find, for example:
`C:\Users\YOUR_NAME\Downloads\offlags`

Keep the `.github` folder and `.gitignore` file. The `.github\workflows\build-windows.yml` file is what tells GitHub how to build the app.

### 3. Create a fresh local repository in GitHub Desktop

1. In GitHub Desktop, choose **File → New repository...**
2. Repository name: `offlags`
3. Local path: choose a parent folder such as `C:\Users\YOUR_NAME\Documents\GitHub`.
4. Do not initialize with a README and do not choose a Git ignore template.
5. Click **Create repository**.

GitHub Desktop creates a new folder named `offlags` under the selected Local path.

### 4. Copy the application files into the new repository

1. Open the extracted project folder from step 2.
2. Select everything inside it, including `.github` and `.gitignore`.
3. Copy those files and folders into the new repository folder created by GitHub Desktop.
4. If Windows asks whether to replace a file, choose **Replace**.

Do not copy a `.git` folder from another repository. This project archive does not contain one.

### 5. Commit and publish

1. Return to GitHub Desktop. The changed project files should appear in the left pane.
2. In the lower-left **Summary** field, enter `Initial offlags project`.
3. Click **Commit to main**.
4. Click **Publish repository** near the top.
5. In the Account dropdown, choose the GitHub account you are using now.
6. Repository name: `offlags`. Choose whether to keep it private.
7. Click **Publish repository**.

### 6. Download the Windows build

1. Open the repository on GitHub and select **Actions**.
2. Open the workflow run named **Build offlags for Windows**.
3. When it finishes with a green check, open the run summary.
4. Under **Artifacts**, download `offlags-win-x64`.
5. Extract the downloaded ZIP and launch `offlags.exe`.

If the Actions tab shows that workflows are disabled, open the tab and choose the option to enable workflows for the repository.

## What the workflow does

- Runs on GitHub's hosted Windows runner.
- Installs the .NET 10 SDK.
- Restores and builds the WPF project.
- Publishes a self-contained, single-file Windows x64 application.
- Uploads `offlags-win-x64.zip` as a GitHub Actions artifact.

A new build runs on pushes to `main` or `master`, pull requests, or when manually started from the Actions tab.

## Current application features

- Dark graphite and blue WPF interface.
- Network adapter, gateway, DNS resolution and ICMP reachability checks.
- DNS profiles: Cloudflare, Google, Quad9, OpenDNS and AdGuard.
- Apply selected DNS to a chosen network adapter and restore automatic DNS.
- DNS cache flush, Winsock reset, IP renew and active adapter restart actions with confirmation.
- Local operation log and basic settings.

## Notes

- The build has not been compiled on the author's machine as part of this archive preparation; GitHub Actions performs the first Windows build.
- ICMP can be blocked by a router, provider or destination host. A failed ping alone does not prove that the internet is unavailable.
- Automatic fastest-DNS benchmarking and live throughput measurement are not implemented yet.
- DNS changes and system repair operations require Windows administrator approval (UAC). Some operations can temporarily interrupt internet access.
