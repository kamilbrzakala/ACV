# "Change identity data" request: proof of concept on oim_dev (OneIM_DEV)

An editor requests a change of phone, mobile phone or room for an identity. The editor can only pick
identities of the companies assigned to the editor's application role. Built and tested 2026-12-29.

## How it works
1. The product "Change identity data" is in the shop "Identity maintenance". Only members of a role below
   `Custom\Identity data editors` are customers, so nobody else sees it.
2. The form lists the allowed identities, fills in the current values, and checks phone numbers.
3. Approval: company check (automatic), then `Custom\Identity data approvers`.
4. The process `CCC_PersonWantsOrg_ChangeIdentityData` checks the company again and writes only the changed values.

## Which companies may an editor change?
- One application role per editor group below `Custom\Identity data editors`, here `Flexso editors`.
- The companies are extended properties in the group "Identity editor companies", assigned to that role.
  The property has the same name as the company (FirmPartner). Samples: AMAZON and GOOGLE.
- If a company is renamed, rename the property too. Until then editors lose access to it.
- Add a company or editor group in Manager. No compile is needed.
- The rule itself is in `Scripts\Scope_Rule.sql`. Changing the rule needs a build and a compile.

## Other changes
- Approval on or off: configuration parameter `Custom\IdentityEdit\RequireApproval`.
- Add a property: add an Old and a New field in the build script, a read line in `Param_TargetIdentity_Change.vb`,
  two lines in `Process_PreCode.vb` and one process parameter. Then build and compile.
- Check that the HR sync does not overwrite the property, and that it has "Log changes".

## Files
| File | Purpose |
|---|---|
| `Build-IdentityEditPoC.ps1` | Creates or updates everything. Can be run again. Compile afterwards with `Tools\Compile-OneIMDev.ps1` |
| `Create-TestData.ps1` | Test identities "PoC ..." and test companies FLEXSO and POC-OTHER |
| `Test-IdentityEditPoC.ps1` | End-to-end test through the portal API. |
| `Test-Common.ps1`, `Portal-Helpers.ps1` | Functions for the test |
| `test-results.txt` | Last result: 17 checks, plus one added later and run separately (last line). All passed |
| `Scripts\` | Scripts and SQL conditions |

## Known limits
- If an identity changes company while the request waits for approval, the request ends as approved but nothing is
  changed (test 16). A real version should tell the editor.
- The change log shows the service account as the user. The requester and approver are found through the process ID,
  which points to the request.
- The change log is kept for 30 days and is not exported. The request history is kept separately.

## Remove
Delete in this order: process, shop "Identity maintenance", multi-request resource, service item and category
"Identity data", request property, approval policy and workflow, script, extended properties, application roles,
configuration parameter `Custom\IdentityEdit`, test identities and test companies. Then compile.

# Option 2: direct edit in the portal

Guide with screenshots for both options: https://claude.ai/artifact/4vF3M15ueJVXiJqq3F5yKu (images in `Screenshots\`).

1. `Build-Option2.ps1` creates the role `Custom\Identity direct editors\Flexso direct editors`, the permissions group
   `CCC_IdentityEdit_Direct`, and for testing only `CCC_PoC_PortalAdmin` with its role. No compile is needed.
2. Restart the API server. It caches permissions groups and program functions.
3. Administration Portal, Web Portal: add the company rule to "Identities which can be edited by the current user", and
   Phone and PhoneMobile to "Personal properties of identities that can be edited". Apply globally. The administrator needs
   edit rights on QBMFileRevision. The API servers stop or restart to load the change.
4. `Test-Option2.ps1` checks the result. Last run: 14 of 14 (`test-results-option2.txt`).

The change is made at once, without approval. The change log names the editor.

Remove: set both portal settings back to the original value and apply globally, then delete the roles, the two groups and
the test identities. Not tested. `portal-config-backup-before-option2.json` is the portal configuration from before.

# Option 3: direct edit, independent of the manager page

Same result as option 2, on another page: Data administration > Data Explorer > Identities. No manager filter is preselected.

1. `Build-Option3.ps1` creates the role `Custom\Identity company editors\Flexso company editors` (companies as extended
   properties), the permissions group `CCC_IdentityEdit_Company` with the program function `Portal_UI_PersonAdmin`, and the
   test identity PoC CompanyEditor. No compile is needed.
2. Administration Portal, Web Portal, Create configuration key, "API method configuration", `admin/person`. Put
   `Scripts\Option3_PortalFilter.sql` in "Filter condition" and apply globally. The filter only limits members of the roles
   below `Custom\Identity company editors`; for everybody else nothing changes. Without it the list shows all identities.
3. Phone and PhoneMobile must be in "Personal properties of identities that can be edited", as for option 2.
4. Restart the API server. The first start can take a few minutes because it updates its files.
5. `Test-Option3.ps1` checks the result. Last run: 18 of 18 (`test-results-option3.txt`).

The buttons Create identity and Delete are visible, but the permissions group refuses both.

Remove: delete the configuration key and apply globally, then the roles, the group and the test identity. Not tested.
`portal-config-backup-before-option3.json` is the portal configuration from before.