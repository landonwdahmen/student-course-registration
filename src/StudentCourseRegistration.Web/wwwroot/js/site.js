const today = document.getElementById("today");
const now = new Date();
today.dateTime = now.toISOString();
today.textContent = new Intl.DateTimeFormat("en-US", { dateStyle: "full" }).format(now);

for (const registrationForm of document.querySelectorAll("[data-registration-form]")) {
    const selectionCount = registrationForm.querySelector("[data-selection-count]");
    const submitButton = registrationForm.querySelector('button[type="submit"]');
    if (!selectionCount || !submitButton) continue;

    const updateSelection = () => {
        const selected = registrationForm.querySelectorAll('input[type="checkbox"]:checked').length;
        selectionCount.textContent = `${selected} selected`;
        submitButton.disabled = selected === 0;
    };
    registrationForm.addEventListener("change", updateSelection);
    window.addEventListener("pageshow", updateSelection);
    updateSelection();
}

document.addEventListener("submit", event => {
    const prompt = event.submitter?.dataset.confirm ?? event.target.dataset.confirm;
    if (prompt && !window.confirm(prompt)) {
        event.preventDefault();
    }
});
