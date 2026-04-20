document.addEventListener("DOMContentLoaded", function () {

    const btn = document.getElementById("hamburgerBtn");
    const menu = document.getElementById("fullscreenMenu");

    if (btn && menu) {

        btn.addEventListener("click", function () {
            btn.classList.toggle("open");
            menu.classList.toggle("open");
            document.body.classList.toggle("no-scroll");
        });
        
    }

});

