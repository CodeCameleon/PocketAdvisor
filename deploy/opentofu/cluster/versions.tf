# The tool, the provider and the protection of the state of the cluster stack.
#
# The OpenTofu release is pinned to a minor version: the same one CI installs
# (.github/scripts/install-opentofu.sh). The provider is pinned by the constraint below and,
# exactly, by .terraform.lock.hcl, which is committed. Updating either is a reviewed change of
# the constraint (if needed), the lock file and a new plan, never a deleted lock file.
terraform {
  required_version = "~> 1.12.0"

  required_providers {
    # Creates the cluster through the Docker API, with the kind library, like the kind CLI.
    kind = {
      source  = "tehcyx/kind"
      version = "~> 0.9"
    }
  }

  # The state holds the client key and certificate of the cluster's admin user, so the state
  # and every saved plan are encrypted. The passphrase is an input, never a file in Git
  # (README section 9.4). Without it the state cannot be read: keep it in a password manager.
  # enforced = true: an unencrypted state or plan is never written, not even by mistake.
  encryption {
    key_provider "pbkdf2" "passphrase" {
      passphrase = var.state_passphrase
    }

    method "aes_gcm" "passphrase" {
      keys = key_provider.pbkdf2.passphrase
    }

    state {
      method   = method.aes_gcm.passphrase
      enforced = true
    }

    plan {
      method   = method.aes_gcm.passphrase
      enforced = true
    }
  }
}
