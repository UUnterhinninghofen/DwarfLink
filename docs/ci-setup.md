# CI setup: access to ElfTools.NET

DwarfLink includes the private repository `UUnterhinninghofen/ElfTools.NET`
as the submodule `external/ElfTools.NET`. The `GITHUB_TOKEN` of a workflow can
only read its own repository, so `.github/workflows/build.yml` checks out the
submodule with a **deploy key**: an SSH key pair whose public key is registered
read-only on ElfTools.NET and whose private key is stored as the secret
`ELFTOOLS_DEPLOY_KEY` in DwarfLink.

The steps are done once by the owner of both repositories.

## 1. Create the key pair

On any machine with OpenSSH (Windows 10 and later, Linux, macOS), in an empty
folder:

```sh
ssh-keygen -t ed25519 -N "" -C "DwarfLink CI read access to ElfTools.NET" -f elftools_deploy_key
```

This writes `elftools_deploy_key` (private key) and `elftools_deploy_key.pub`
(public key). The key must have no passphrase (`-N ""`), because the workflow
cannot enter one.

## 2. Register the public key on ElfTools.NET

1. Open <https://github.com/UUnterhinninghofen/ElfTools.NET/settings/keys>
   (ElfTools.NET → Settings → Security → Deploy keys) and choose
   **Add deploy key**.
2. Title: `DwarfLink CI`.
3. Key: the complete content of `elftools_deploy_key.pub` (one line starting
   with `ssh-ed25519`).
4. Leave **Allow write access** unticked.
5. Choose **Add key**.

## 3. Store the private key as a secret in DwarfLink

1. Open <https://github.com/UUnterhinninghofen/DwarfLink/settings/secrets/actions>
   (DwarfLink → Settings → Secrets and variables → Actions) and choose
   **New repository secret**.
2. Name: `ELFTOOLS_DEPLOY_KEY`.
3. Secret: the complete content of `elftools_deploy_key`, including the lines
   `-----BEGIN OPENSSH PRIVATE KEY-----` and
   `-----END OPENSSH PRIVATE KEY-----`.
4. Choose **Add secret**.

## 4. Delete the local key files

The private key now lives only in the secret. Delete both files:

```sh
rm elftools_deploy_key elftools_deploy_key.pub
```

(PowerShell: `Remove-Item elftools_deploy_key, elftools_deploy_key.pub`.)

## 5. Check

Re-run the workflow of an open pull request (Actions → the failed run →
**Re-run all jobs**), or start it with **Run workflow** on the Actions page
(`workflow_dispatch`). The step *Check out ElfTools.NET (submodule)* must
succeed on both runners.

## Notes

- **Local clones** need no setup beyond normal GitHub access to both
  repositories: the submodule URL is relative (`../ElfTools.NET.git`), so it
  is fetched over the same protocol as DwarfLink itself.

  ```sh
  git clone --recurse-submodules https://github.com/UUnterhinninghofen/DwarfLink.git
  ```

  In an existing clone: `git submodule update --init`. `--recurse-submodules`
  also fetches ElfTools.NET's own submodule `reference/pyelftools` (public);
  DwarfLink does not need it, but it does no harm.
- **Updating ElfTools.NET** is a normal commit in DwarfLink:
  `git submodule update --remote external/ElfTools.NET`, build, test, commit
  the new submodule pointer. The workflow always checks out exactly the
  pinned commit.
- **Pull requests from forks and Dependabot** do not receive repository
  secrets; their builds fail at the ElfTools.NET checkout. For Dependabot,
  the same secret can be added under Settings → Secrets and variables →
  Dependabot.
- **Alternative to the deploy key:** a fine-grained personal access token
  with *Contents: Read-only* on ElfTools.NET, stored as a secret and passed as
  `token:` instead of `ssh-key:` in the same step. It expires and is tied to a
  person, so the deploy key is preferred.
