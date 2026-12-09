const today = document.getElementById("today");
const now = new Date();
today.dateTime = now.toISOString();
today.textContent = new Intl.DateTimeFormat("en-US", { dateStyle: "full" }).format(now);
