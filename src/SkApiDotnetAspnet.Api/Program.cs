// The image's entrypoint: serve (default) | migrate | healthcheck (API family contract).

var command = args.Length > 0 ? args[0] : "serve";
var rest = args.Length > 0 ? args[1..] : args;
return command switch
{
    "serve" => await App.ServeAsync(rest).ConfigureAwait(false),
    "migrate" => await App.MigrateAsync().ConfigureAwait(false),
    "healthcheck" => await App.HealthcheckAsync().ConfigureAwait(false),
    _ => App.Usage(),
};
