const form = document.getElementById("form");
const msg = document.getElementById("msg");
const username = document.getElementById("username");
const password = document.getElementById("password");

function setInvalid(on) {
    username.classList.toggle("invalid", on);
    password.classList.toggle("invalid", on);
}

[username, password].forEach(input =>
    input.addEventListener("input", () => {
        setInvalid(false);
        msg.textContent = "";
    })
);

form.addEventListener("submit", async (e) => {
    e.preventDefault();
    setInvalid(false);

    const res = await fetch("/login?useCookies=true", {
        method: "POST",
        headers: { "Content-Type": "application/json" },

        body: JSON.stringify({
            email: username.value,
            password: password.value
        })
    });

    if (res.ok) {
        window.location.href = "/dashboard";
    } else {
        setInvalid(true);
        msg.textContent = "Wrong username or password.";
    }
});
