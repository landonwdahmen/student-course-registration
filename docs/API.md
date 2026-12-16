# Version 2.0 student API

The API runs alongside Razor in the same ASP.NET Core app. All routes require the existing HTTPS Identity cookie and the Student role. Catalog eligibility and status belong to the account in that cookie. Each POST requires an `application/json` body and the `RequestVerificationToken` header containing the request token from the signed-in catalog form. The matching secure antiforgery cookie travels with the same-origin request.

| Method and path | Input | Successful HTTP response |
|---|---|---|
| `GET /api/course-offerings` | Optional `search` up to 120 characters, positive integer `semesterId`, and `sort` up to 20 characters. | `200` with effective filters, student profile availability and grouped offerings. No matches produce an empty `groups` array. |
| `POST /api/registrations` | `{"offeringIds":[6,7]}` with 1–20 positive integer IDs. A single ID uses the same request shape. | `200` with an `outcomes` array. |
| `POST /api/registrations/{offeringId}/resubmit` | Positive offering ID in the path and `{"version":1234}` with the unsigned version from that student's current course details form. | `200` with the same `outcomes` contract containing one result. |

Supported sort values are `number-asc`, `number-desc`, `name-asc`, `name-desc`, `semester-asc` and `semester-desc`. Unknown sort values fall back to `number-asc`. An unavailable positive semester ID falls back to all available semesters. Search matches course number or name case-insensitively, treating SQL pattern characters literally.

```json
{
  "filters": { "search": "CSC 250", "semesterId": 2, "sort": "number-asc" },
  "hasStudentProfile": true,
  "groups": [
    { "semesterId": 2, "label": "Spring 2027", "courses": [
      {
        "offeringId": 7, "number": "CSC 250", "name": "Computer Science II", "credits": 4,
        "prerequisites": ["CSC 150"], "eligibility": "Missing: CSC 150", "missingPrerequisites": true,
        "registrationStatus": null, "canRequest": true, "canResubmit": false,
        "detailsUrl": "/CourseCatalog/Details/7?search=CSC%20250&semesterId=2&sort=number-asc"
      }
    ] }
  ]
}
```

`canRequest` indicates whether a new request can be submitted for evaluation. The server can still reject it for prerequisites or availability. `eligibility` is null when there are no prerequisites or no student profile. `registrationStatus` is null when the student has no record for the offering.

```json
{
  "outcomes": [
    { "offeringId": 6, "succeeded": true, "status": "Pending",
      "message": "CSC 150 (Spring 2027): Request submitted. Pending administrator review." },
    { "offeringId": 7, "succeeded": false, "status": null,
      "message": "CSC 250 (Spring 2027): Missing completed prerequisites: CSC 150." }
  ]
}
```

A well-formed submission returns one outcome per distinct offering in input order, including when every result is unsuccessful. `200` describes successful processing of the request envelope. Each `succeeded` value describes the individual operation, with independent saves for eligible offerings. Duplicate records, unknown or expired offerings, missing prerequisites or profiles, invalid transitions and stale versions use unsuccessful outcomes. The catalog calculates its success and failure counts from those outcomes and displays each service message. On an unconfirmed submission, check My Registrations, then reload the catalog before submitting again. A filter change alone leaves registration submission disabled.

| HTTP status | Meaning |
|---|---|
| `400` | Malformed JSON, unknown request properties, out-of-range identifiers, missing version, empty or oversized batch, invalid query types, or missing or invalid antiforgery token. Validation Problem Details include an `errors` object for binding and DTO errors. |
| `401` | Identity sign-in is required. |
| `403` | The signed-in account lacks the Student role. |
| `404` / `405` | No matching API route or HTTP method. |
| `413` | A POST body exceeds 4 KiB. |
| `415` | A POST used an unsupported content type. |
| `500` | Unexpected processing failure. The response contains generic Problem Details. Some items may already have been saved when an error interrupts a batch. |

Cookie challenges and forbids use ASP.NET Core 10's API endpoint metadata to return HTTP statuses. The same cookie still supports redirects in Razor. PostgreSQL's unique student/offering index protects duplicate inserts, and the resubmit endpoint delegates the version and optimistic concurrency checks to the same service the details form uses. No account identifiers or EF entities are part of the JSON contract. [ASP.NET Core cookie behavior](https://learn.microsoft.com/en-us/dotnet/core/compatibility/aspnet-core/10/cookie-authentication-api-endpoints) · [Antiforgery](https://learn.microsoft.com/en-us/aspnet/core/security/anti-request-forgery?view=aspnetcore-10.0)
