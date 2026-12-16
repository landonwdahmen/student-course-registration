// Enhance the existing GET and POST forms while preserving their MVC actions.
const catalogPanel = document.querySelector("[data-catalog-api]");
const filterForm = catalogPanel.querySelector("[data-catalog-filters]");
const registrationForm = catalogPanel.querySelector("[data-catalog-registration]");
const results = catalogPanel.querySelector("[data-catalog-results]");
const statusMessage = catalogPanel.querySelector("[data-catalog-status]");
const feedback = catalogPanel.querySelector("[data-catalog-feedback]");
const recovery = catalogPanel.querySelector("[data-catalog-recovery]");
const requestButton = registrationForm.querySelector('button[type="submit"]');
const selectionCount = registrationForm.querySelector("[data-selection-count]");
const token = registrationForm.elements.__RequestVerificationToken.value;
const maxOfferings = Number(catalogPanel.dataset.maxOfferings);
let currentSearch;
let submitting = false;
let needsRefresh = false;

function element(tag, text, className) {
    const node = document.createElement(tag);
    // Render response strings as text so they cannot become executable markup.
    if (text !== undefined) node.textContent = text;
    if (className) node.className = className;
    return node;
}

function registrationStatus(status) {
    const label = element("span", status === "Pending" ? "Request pending" : status, "registration-status");
    label.dataset.status = status;
    return label;
}

function renderCourse(course, semester) {
    const row = element("tr");
    row.dataset.offeringId = course.offeringId;
    const number = element("th", course.number);
    number.scope = "row";

    const name = element("td");
    const choice = element("div", undefined, "catalog-course-choice");
    if (course.canRequest) {
        const checkbox = element("input", undefined, "form-check-input");
        checkbox.type = "checkbox";
        checkbox.name = "OfferingIds";
        checkbox.value = course.offeringId;
        checkbox.setAttribute("aria-label", `Select ${course.number} for ${semester}`);
        choice.append(checkbox);
    }
    const links = element("div");
    const details = element("a", course.name);
    details.href = course.detailsUrl;
    links.append(details);
    if (course.registrationStatus) links.append(registrationStatus(course.registrationStatus));
    if (course.canResubmit) {
        const resubmit = element("a", `Review and resubmit ${course.number}`);
        resubmit.href = details.href;
        links.append(resubmit);
    }
    choice.append(links);
    name.append(choice);

    const prerequisites = element("td");
    if (course.prerequisites.length === 0) {
        prerequisites.append(element("span", "No prerequisites", "catalog-muted"));
    } else {
        const list = element("ul", undefined, "catalog-prerequisites");
        for (const prerequisite of course.prerequisites) list.append(element("li", prerequisite));
        prerequisites.append(list);
        if (course.eligibility) {
            prerequisites.append(element("span", course.eligibility,
                course.missingPrerequisites ? "registration-error" : "catalog-muted"));
        }
    }
    row.append(number, name, element("td", course.credits), prerequisites);
    return row;
}

function renderCatalog(page) {
    const fragment = document.createDocumentFragment();
    const template = catalogPanel.querySelector("[data-catalog-term]");
    for (const group of page.groups) {
        const section = template.content.firstElementChild.cloneNode(true);
        const heading = section.querySelector("h2");
        heading.id = `semester-${group.semesterId}`;
        heading.textContent = group.label;
        for (const node of [section, section.querySelector('[role="region"]'), section.querySelector("table")]) {
            node.setAttribute("aria-labelledby", heading.id);
        }
        const body = section.querySelector("tbody");
        for (const course of group.courses) body.append(renderCourse(course, group.label));
        fragment.append(section);
    }
    const empty = page.groups.length === 0;
    if (empty) fragment.append(element("p", "No available courses match your selections.", "catalog-empty"));
    results.replaceChildren(fragment);
    registrationForm.querySelector("[data-catalog-actions]").hidden = empty;
    registrationForm.querySelector("[data-request-actions]").hidden = !page.hasStudentProfile;
    registrationForm.querySelector("[data-profile-required]").hidden = page.hasStudentProfile;
}

function updateSelection() {
    const count = results.querySelectorAll('input[name="OfferingIds"]:checked').length;
    selectionCount.textContent = count > maxOfferings
        ? `${count} selected. Select up to ${maxOfferings} courses.`
        : `${count} selected`;
    requestButton.disabled = Boolean(currentSearch) || submitting || needsRefresh || count === 0 || count > maxOfferings;
}

function rejectionMessage(status) {
    if (status === 401) return "Your sign-in has expired. Sign in again and reopen the catalog.";
    if (status === 403) return "This action requires a student account. Sign in as a student and reopen the catalog.";
    if (status === 400) return "The request could not be accepted. Reload the catalog before trying again.";
    return "The server could not complete this request.";
}

async function searchCatalog(parameters) {
    if (submitting) return;
    // A slow response for an older search must never replace newer results.
    currentSearch?.abort();
    const search = new AbortController();
    currentSearch = search;
    statusMessage.textContent = "Loading courses…";
    results.setAttribute("aria-busy", "true");
    updateSelection();

    try {
        const url = new URL(catalogPanel.dataset.catalogApi, location.origin);
        url.search = parameters;
        const response = await fetch(url, { mode: "same-origin", signal: search.signal });
        const page = response.ok ? await response.json() : null;
        if (currentSearch !== search) return;
        if (!page) {
            statusMessage.textContent = rejectionMessage(response.status);
            if (response.status === 401 || response.status === 403) {
                needsRefresh = true;
                recovery.hidden = false;
            }
            return;
        }
        renderCatalog(page);
        statusMessage.textContent = page.groups.length === 0 ? "" : "Course results updated.";
        feedback.replaceChildren();

        const pageUrl = new URL(filterForm.action);
        for (const [key, value] of Object.entries(page.filters)) {
            filterForm.elements.namedItem(key).value = value ?? "";
            if (value && (key !== "sort" || parameters.has("sort"))) pageUrl.searchParams.set(key, value);
        }
        if (pageUrl.href !== location.href) history.pushState(null, "", pageUrl);
    } catch {
        if (currentSearch === search) {
            statusMessage.textContent = "Could not load courses. The previous results are still shown. Try Apply again.";
        }
    } finally {
        if (currentSearch === search) {
            currentSearch = undefined;
            results.removeAttribute("aria-busy");
            updateSelection();
        }
    }
}

filterForm.addEventListener("submit", event => {
    event.preventDefault();
    const parameters = new URLSearchParams(new FormData(filterForm));
    if (!parameters.get("semesterId")) parameters.delete("semesterId");
    void searchCatalog(parameters);
});
filterForm.querySelector("a").addEventListener("click", event => {
    if (event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
    event.preventDefault();
    void searchCatalog(new URLSearchParams());
});
window.addEventListener("popstate", () => location.reload());

function showOutcomes(outcomes) {
    const section = element("section", undefined, "registration-feedback");
    const heading = element("h2", "Registration results");
    heading.id = "registration-results";
    heading.tabIndex = -1;
    section.setAttribute("aria-labelledby", heading.id);
    const succeeded = outcomes.filter(outcome => outcome.succeeded).length;
    const summary = element("p", `${succeeded} succeeded, ${outcomes.length - succeeded} failed.`);
    summary.id = "registration-summary";
    heading.setAttribute("aria-describedby", summary.id);
    const messages = element("ul", undefined, "mb-0");
    for (const outcome of outcomes) {
        const message = element("li", undefined, outcome.succeeded ? undefined : "registration-error");
        message.append(element("strong", outcome.succeeded ? "Success:" : "Failed:"), ` ${outcome.message}`);
        messages.append(message);
        if (outcome.succeeded) {
            const row = results.querySelector(`tr[data-offering-id="${outcome.offeringId}"]`);
            const choice = row.querySelector(".catalog-course-choice");
            choice.querySelector("input").remove();
            choice.querySelector("div").append(registrationStatus(outcome.status));
        }
    }
    section.append(heading, summary, messages);
    feedback.replaceChildren(section);
    heading.focus();
}

registrationForm.addEventListener("change", updateSelection);
window.addEventListener("pageshow", updateSelection);
registrationForm.addEventListener("submit", async event => {
    event.preventDefault();
    if (requestButton.disabled) return;
    const offeringIds = new FormData(registrationForm).getAll("OfferingIds").map(Number);
    submitting = true;
    updateSelection();
    feedback.replaceChildren();
    statusMessage.textContent = "Submitting registration requests…";

    try {
        const response = await fetch(catalogPanel.dataset.registrationApi, {
            method: "POST",
            mode: "same-origin",
            headers: { "Content-Type": "application/json", "RequestVerificationToken": token },
            body: JSON.stringify({ offeringIds })
        });
        if (response.status >= 500) throw new Error("Unconfirmed submission");
        if (response.ok) {
            const { outcomes } = await response.json();
            statusMessage.textContent = "";
            showOutcomes(outcomes);
        } else {
            statusMessage.textContent = rejectionMessage(response.status);
            needsRefresh = [400, 401, 403].includes(response.status);
            recovery.hidden = !needsRefresh;
        }
    } catch {
        // A disconnected browser cannot know which outcomes PostgreSQL already saved.
        needsRefresh = true;
        recovery.hidden = false;
        statusMessage.textContent = "The submission could not be confirmed.";
    } finally {
        submitting = false;
        updateSelection();
    }
});

updateSelection();
