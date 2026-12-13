variable "state_passphrase" {
  description = "The passphrase the state and the saved plans are encrypted with (TF_VAR_state_passphrase). At least 16 characters."
  type        = string
  sensitive   = true
  nullable    = false

  validation {
    condition     = length(var.state_passphrase) >= 16
    error_message = "The state passphrase must be at least 16 characters long."
  }
}

variable "cluster_name" {
  description = "The Kind cluster (deploy/kind/cluster.yaml). Its context is kind-<name>, and its nodes are named <name>-*."
  type        = string
  default     = "pocketadvisor"
}

variable "kubeconfig_path" {
  description = "The kubeconfig file that holds the context of the cluster."
  type        = string
  default     = "~/.kube/config"
}

variable "environments" {
  description = "The environments to prepare: a namespace and its two Secrets each. Every one needs deploy/environments/<name>/values.yaml."
  type        = list(string)
  default     = ["dev", "staging"]
}

variable "database_credentials" {
  description = "The PostgreSQL superuser of each environment. They must match ConnectionStrings:DefaultUsername and DefaultPassword in that environment's SecureStore."
  type = map(object({
    username = string
    password = string
  }))
  sensitive = true
  nullable  = false

  validation {
    condition     = alltrue([for credentials in values(var.database_credentials) : length(credentials.username) > 0 && length(credentials.password) >= 12])
    error_message = "Every environment needs a username and a password of at least 12 characters."
  }
}

variable "secure_store_files" {
  description = "The SecureStore of an environment (secrets.bin and secrets.key), when it is not the backend's store (Backend/PocketAdvisor.WebApplication). Paths, not contents."
  type = map(object({
    store = string
    key   = string
  }))
  default  = {}
  nullable = false
}

variable "bootstrap_root_application" {
  description = "Whether to apply the root Application, which hands the environments over to Argo CD. CI turns it off: it creates Applications that follow the commit under test instead of main."
  type        = bool
  default     = true
}
