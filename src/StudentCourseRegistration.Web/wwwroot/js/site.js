const today = document.getElementById("today");
const now = new Date();
today.dateTime = now.toISOString();
today.textContent = new Intl.DateTimeFormat("en-US", { dateStyle: "full" }).format(now);

const registrationForm = document.querySelector("[data-registration-form]");
const selectionCount = registrationForm?.querySelector("[data-selection-count]");
if (selectionCount) {
    const updateCount = () => {
        const selected = registrationForm.querySelectorAll('input[name="OfferingIds"]:checked').length;
        selectionCount.textContent = `${selected} selected`;
    };
    registrationForm.addEventListener("change", updateCount);
    window.addEventListener("pageshow", updateCount);
    updateCount();
}
