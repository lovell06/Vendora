using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Vendora.BuildingBlocks.Messaging.Abstractions;

namespace Vendora.BuildingBlocks.Messaging.RabbitMq;

public static class DependencyInjection
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddRabbitMqMessagePublisher(Action<RabbitMqOptions>? configure = null)
        {
            services.AddRabbitMqOptions(configure);

            services.TryAddSingleton<RabbitMqMessagePublisher>();

            services.TryAddSingleton<IMessagePublisher>(provider 
                => provider.GetRequiredService<RabbitMqMessagePublisher>());

            return services;
        }

        public IServiceCollection AddRabbitMqMessageConsumer(
            Action<RabbitMqConsumerOptions> consumerConfigure,
            Action<RabbitMqOptions>? configure = null)
        {
            return services
                .AddRabbitMqOptions(configure)
                .AddRabbitMqConsumerOptions(consumerConfigure)
                .AddHostedService<RabbitMqMessageConsumer>();
        }

        private IServiceCollection AddRabbitMqOptions(Action<RabbitMqOptions>? configure)
        {
            var builder = services.AddOptions<RabbitMqOptions>();

            if (services.All(d => d.ServiceType != typeof(IConfigureOptions<RabbitMqOptions>)))
            {
                builder.BindConfiguration(RabbitMqOptions.SectionName)
                    .Validate(
                        validation: o => !string.IsNullOrWhiteSpace(o.Exchange),
                        failureMessage: "Exchange is required")
                    .ValidateOnStart();
            }

            if (configure is not null)
                builder.Configure(configure);

            return services;
        }

        private IServiceCollection AddRabbitMqConsumerOptions(Action<RabbitMqConsumerOptions> configure)
        {
            services.AddOptions<RabbitMqConsumerOptions>()
                .BindConfiguration(RabbitMqConsumerOptions.SectionName)
                .Validate(
                    validation: o => !string.IsNullOrWhiteSpace(o.QueueName),
                    failureMessage: "QueueName is required")
                .Configure(configure)
                .ValidateOnStart();
            
            return services;
        }
    }
}