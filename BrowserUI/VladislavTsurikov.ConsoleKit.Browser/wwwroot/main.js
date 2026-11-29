const boot=document.getElementById('boot');
try {
 const {dotnet}=await import('./_framework/dotnet.js');
 const runtime=await dotnet.withDiagnosticTracing(false).create();
 runtime.setModuleImports('consolekit',{location:{address:()=>new URL('./',location.href).href}});
 await runtime.runMain(runtime.getConfig().mainAssemblyName,[]);
 boot.hidden=true;
} catch(error){boot.textContent='Unable to start ConsoleKit. Reload the page.';console.error(error);}