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

variable "kind_config_file" {
  description = "The Kind configuration to create the cluster from. Default: deploy/kind/cluster.yaml. Only CI sets it, for a negative control."
  type        = string
  default     = null
}
