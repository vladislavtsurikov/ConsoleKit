using System.Net;
using Microsoft.AspNetCore.Http;

namespace VladislavTsurikov.ConsoleKit.AspNetCore;

internal static class DashboardLanding
{
    internal static IResult SignIn(DashboardOptions options, bool forbidden)
    {
        var title = forbidden ? "Administrator access required" : "Sign in to ConsoleKit";
        var message = forbidden
            ? "The current account cannot view server logs. Sign in with an administrator account."
            : "Server logs are available only to authorized administrators.";
        var signIn = WebUtility.HtmlEncode(options.SignInPath);
        var form = string.IsNullOrEmpty(options.JsonLoginPath) ? "" : """
            <form id="login" data-endpoint="LOGIN_PATH">
                <label>Username<input name="username" autocomplete="username" required></label>
                <label>Password<input name="password" type="password" autocomplete="current-password" required></label>
                <button type="submit">Sign in</button>
                <p id="error" role="alert"></p>
            </form>
            <script>
            const form=document.getElementById('login');
            form.addEventListener('submit',async e=>{
                e.preventDefault();
                const button=form.querySelector('button');
                if(button.disabled)return;
                button.disabled=true;
                const error=document.getElementById('error');
                error.textContent='';
                try{
                    const r=await fetch(form.dataset.endpoint,{method:'POST',credentials:'same-origin',headers:{'Content-Type':'application/json'},body:JSON.stringify(Object.fromEntries(new FormData(form)))});
                    if(r.ok){location.reload();return;}
                    error.textContent='Sign-in failed. Check your account and try again.';
                }catch{error.textContent='Connection failed. Try again.';}
                finally{form.elements.password.value='';button.disabled=false;}
            });
            </script>
            """.Replace("LOGIN_PATH",WebUtility.HtmlEncode(options.JsonLoginPath));
        return Results.Text("""
            <!DOCTYPE html><html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
            <title>ConsoleKit</title><style>
            *{box-sizing:border-box}body{margin:0;min-height:100dvh;display:grid;place-items:center;background:#27292f;color:#eceef4;font:16px system-ui;padding:24px}main{width:min(100%,400px);padding:28px;background:#30333b;border:1px solid #454954;border-radius:12px}h1{font-size:24px;margin:0 0 12px}p{color:#c4c8d3;line-height:1.5}form,label{display:grid;gap:8px}form{gap:16px}input,button,a{font:inherit}input,button{min-height:44px;border:1px solid #686c79;border-radius:6px;padding:10px}input{width:100%;background:#22242a;color:#fff}button{background:#82c589;color:#16271b;font-weight:600}a{color:#a6d1fa}#error{color:#ffb4b4;margin:0}nav{display:flex;gap:16px;flex-wrap:wrap;margin-top:16px}
            </style></head><body><main><h1>ConsoleKit</h1><h2>PAGE_TITLE</h2><p>PAGE_MESSAGE</p>LOGIN_FORM<nav><a href="SIGN_IN_PATH">Open application</a><a href="">Retry</a></nav></main></body></html>
            """.Replace("PAGE_TITLE",title).Replace("PAGE_MESSAGE",message).Replace("SIGN_IN_PATH",signIn).Replace("LOGIN_FORM",form),
            "text/html; charset=utf-8");
    }
}
