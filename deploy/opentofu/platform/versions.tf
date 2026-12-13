# The tool, the providers and the protection of the state of the platform stack.
#
# Pinned like the cluster stack: the OpenTofu minor version here and in
# .github/scripts/install-opentofu.sh, the providers by their constraints and, exactly, by the
# committed .terraform.lock.hcl.
terraform {
  required_version = "~> 1.12.0"

  required_providers {
    # Namespaces and Secrets: kinds the Kubernetes API always serves.
    kubernetes = {
      source  = "hashicorp/kubernetes"
      version = ">= 2.36.0, < 4.0.0"
    }
    # The Argo CD manifests and the root Application. kubernetes_manifest of the kubernetes
    # provider needs the CustomResourceDefinition of an object already at plan time, so it
    # cannot plan the Argo CD objects of a cluster where Argo CD is not installed yet.
    kubectl = {
      source  = "alekc/kubectl"
      version = "~> 2.1"
    }
    # Downloads the pinned Argo CD manifest, which is checked before it is used.
    http = {
      source  = "hashicorp/http"
      version = "~> 3.4"
    }
  }

  # The state and every saved plan contain the database passwords and the SecureStore key of
  # the environments, so both are encrypted (README section 9.4). enforced = true: an
  # unencrypted state or plan is never written.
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
