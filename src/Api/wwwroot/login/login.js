const form = document.getElementById("form");
const msg = document.getElementById("msg");

form.addEventListener("submit", async (e) => {
    e.preventDefault();

    const res = await fetch("/login?useCookies=true", {
        method: "POST",
        headers: { "Content-Type": "application/json" },

        body: JSON.stringify({
            email: document.getElementById("username").value,
            password: document.getElementById("password").value
        })
    });

    if (res.ok) {
        window.location.href = "/";
    } else {
        msg.textContent = "Wrong username or password.";
    }
});
