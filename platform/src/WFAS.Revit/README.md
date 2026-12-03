# WFAS.Revit prototype

Build with dotnet build -p:RevitVersion=2024 -p:RevitApiDir=PATH (matching SDK required).
ExternalEventQueue must be created in valid API context and disposed only after producers stop and pending callbacks finish. Do not await its tasks synchronously on the Revit UI thread. Re-raising from Execute and Pending behavior need actual Revit integration tests; no compatibility claim yet. Delegates must not return API objects or perform asynchronous API work. Document guard is session-local, not persistent identity.
Transactions.Run is for standalone synchronous transactions only. Pending failure processing and rollback failure require additional policy before production use. No automatic retry or central model changes.
