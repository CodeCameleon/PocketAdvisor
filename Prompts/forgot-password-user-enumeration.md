# Forgot Password User Enumeration Fix

**Date:** 2026-12-10

---

## Turn 1

### User Prompt

> I want you to fix the user enumeration audit finding on a new feature branch.

### Assistant Thinking

- Requested access to `D:\GitHub\PocketAdvisor` and found the finding in `Documentation/AUDIT.md` (High: *User enumeration in `ForgotPasswordAsync`*). The audit's file path (`PocketAdvisor.Domain/Services/UserService.cs`) was outdated; the code now lives in `Backend/PocketAdvisor.Services/Implementations/UserService.cs`.
- Confirmed the issue: for an unknown email `ForgotPasswordAsync` returned `Result.Fail(ValidationMessages.UserNotFound)`, which the controller mapped to `400 Bad Request`, while a known email got `204 No Content`.
- Checked the frontend (`forgot-password.ts/.html`): on success it already shows a neutral "Please check your email…" banner, so keeping the existing `204` contract (instead of the audit's suggested `200` + message) is enough and needs no frontend change.
- Checked references to `UserNotFound`: only used in the service, so the resource became dead code after the fix.
- Reviewed existing tests: the unit test `NoResetTokenIsCreatedForAnUnknownEmail` did not assert the result; the integration tests had no unknown-email case. `EmailStub` had no counter for password reset emails. The auth rate limit (5 per client) allows two requests on one client.
- Branch created from `dev` following the existing `fix/...` naming: `fix/forgot-password-user-enumeration`.
- Building/testing was not possible: neither the device shell nor the cloud workspace could reach the .NET SDK download hosts or NuGet. Reviewed the diff manually instead (usings present, designer/resx consistent, EventId 24 unique).
- Noticed two related risks outside the finding's scope: a timing side channel (known emails await the Resend call) and enumeration via `EmailAlreadyExists` on registration.

### Assistant Response

I've fixed the user enumeration finding on a new branch, `fix/forgot-password-user-enumeration`, created from `dev`. Nothing is committed, as your project rules require. **I couldn't build or run the tests**: neither my workspace nor the shell on your laptop can download the .NET 11 SDK or NuGet packages. Please run `dotnet test` locally, or let CI check it.

**The problem:** the audit file points at an old path. The code is now in `Backend/PocketAdvisor.Services/Implementations/UserService.cs`. When someone asked for a password reset for an email with no account, the API returned 400 with "No account associated with the provided email address was found". Everyone else got 204, so the response showed whether an account existed.

**What I changed:**

- **Service:** an unknown email now returns success, the same as a known one, but creates no token and sends no email. It writes a new log line (EventId 24) and leaves the email address out of the log, since it's personal data.
- **API contract:** I kept the 204 response instead of the audit's suggested 200 with a message. The frontend already shows a neutral "check your email" banner, so no frontend change was needed.
- **Unused message:** I removed `UserNotFound` from `ValidationMessages.resx` and its `Designer.cs`.
- **Unit test:** I renamed it to `AnUnknownEmailSucceedsWithoutCreatingAResetTokenOrSendingAnEmail`. It now also checks that the call succeeds; before, it only checked for no token and no email.
- **Integration test:** the new `APasswordResetRequestDoesNotRevealWhetherTheEmailAddressIsRegistered` sends one request for a registered email and one for an unregistered email to the built API. It checks that the status code and response body are the same, and that only the registered address gets an email. I added `CountPasswordResetEmailsAsync` to `EmailStub` for this.

Service change:

```csharp
/// <summary>
/// Logs that no user was found for the forgot password request, so no reset token was generated.
/// The email address is not logged, to keep personal data out of the logs.
/// </summary>
/// <param name="logger">The logger.</param>
[LoggerMessage(EventId = 24, Level = LogLevel.Information,
    Message = "No user was found for the forgot password request, no password reset token was generated.")]
private static partial void LogForgotPasswordUserNotFound(ILogger logger);

// ...

// The response must not reveal whether an account exists for the email address (user enumeration),
// so an unknown address succeeds the same way as a known one, only without a token and an email.
if (user is null)
{
    LogForgotPasswordUserNotFound(Logger);

    return Result.Ok();
}
```

Integration test:

```csharp
[Test]
public async Task APasswordResetRequestDoesNotRevealWhetherTheEmailAddressIsRegistered()
{
    using TestUser user = await TestApi.CreateUserAsync();
    using HttpClient client = TestApi.CreateClient();
    string unknownEmail = TestApi.NewEmail();

    using HttpResponseMessage known = await client.PostAsJsonAsync(
        Routes.ForgotPassword,
        new ForgotPasswordRequest { Email = user.Email }
    );
    using HttpResponseMessage unknown = await client.PostAsJsonAsync(
        Routes.ForgotPassword,
        new ForgotPasswordRequest { Email = unknownEmail }
    );

    using (Assert.EnterMultipleScope())
    {
        Assert.That(known.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
        Assert.That(unknown.StatusCode, Is.EqualTo(known.StatusCode));
        Assert.That(
            await unknown.Content.ReadAsStringAsync(),
            Is.EqualTo(await known.Content.ReadAsStringAsync())
        );
        Assert.That(await EmailStub.CountPasswordResetEmailsAsync(unknownEmail), Is.Zero);
        Assert.That(await EmailStub.CountPasswordResetEmailsAsync(user.Email), Is.EqualTo(1));
    }
}
```

**Two related problems are still open.** I didn't fix them because they're outside this finding:

1. **Response time:** a known email still waits for the call to Resend before the response goes out. That makes it measurably slower, so someone could still tell which emails have accounts by timing the requests. The usual fix is to send the email in the background, for example with a queue or a hosted service.
2. **Registration:** `CreateUserAsync` returns "EmailAlreadyExists", which shows whether an email is registered in the same way. Rate limiting makes this harder to exploit but doesn't remove it, so it's worth noting as a known, accepted risk in the documentation.

`Documentation/AUDIT.md` still lists the finding as open, with the old file path. Do you want me to mark it as resolved and point it to this branch?

---

## Turn 2

### User Prompt

> I just want you to delete the resolved part of the audit.

### Assistant Thinking

The user enumeration finding was the only entry under "## High", so the whole High section (heading, finding and its trailing `---` separator) was removed, leaving the document to start at "## Medium".

### Assistant Response

I deleted the user enumeration finding from `Documentation/AUDIT.md` on the `fix/forgot-password-user-enumeration` branch. It was the only High-severity finding, so I removed the whole "High" heading too, and the document now starts at "Medium". Nothing is committed.

---

## Turn 3

### User Prompt

> Export

### Assistant Response

Exported to `Prompts/forgot-password-user-enumeration.md`.
